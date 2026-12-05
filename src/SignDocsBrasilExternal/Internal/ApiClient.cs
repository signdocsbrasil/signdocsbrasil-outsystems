using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using SignDocsBrasil.OutSystems.Structures;

namespace SignDocsBrasil.OutSystems.Internal
{
    /// <summary>Response of one logical API call (after retries).</summary>
    internal sealed class ApiResponse
    {
        public Outcome Outcome;
        public JsonNode? Body;
    }

    /// <summary>Downloaded binary (pre-signed URL).</summary>
    internal sealed class Download
    {
        public Outcome Outcome;
        public byte[] Content = Array.Empty<byte>();
        public string ContentType = string.Empty;
    }

    internal sealed class CachedToken
    {
        public string AccessToken = string.Empty;
        public string TokenType = "Bearer";
        public string Scope = string.Empty;
        public DateTime ExpiresAtUtc;
    }

    /// <summary>
    /// Raw HTTP client for the SignDocs Brasil API, tuned for the ODC custom code sandbox:
    /// one shared HttpClient, a total time budget below the 95 s ODC execution limit,
    /// retries on 429/502/503/504 honouring Retry-After, and a best-effort static token cache.
    /// </summary>
    internal sealed class ApiClient
    {
        internal const string UserAgent = "signdocs-brasil-outsystems/0.1.0";

        /// <summary>ODC limits a custom code function to 95 s; keep a safety margin.</summary>
        internal static readonly TimeSpan DefaultTotalBudget = TimeSpan.FromSeconds(85);
        internal static readonly TimeSpan DefaultAttemptTimeout = TimeSpan.FromSeconds(30);
        internal const int MaxAttempts = 3;

        /// <summary>ODC "Custom code payload size" limit for inputs and outputs (5.5 MB).</summary>
        internal const long MaxOutputBytes = 5_500_000;

        /// <summary>Renew the token this long before it expires (same as the official SDKs).</summary>
        internal static readonly TimeSpan TokenRefreshSkew = TimeSpan.FromSeconds(30);

        // Static on purpose: ODC may reuse the execution context between calls, so a warm
        // container keeps the connection pool and the token cache. Nothing relies on it.
        private static readonly HttpClient SharedHttp = CreateDefaultHttpClient();
        private static readonly ConcurrentDictionary<string, CachedToken> TokenCache = new();

        private readonly HttpClient _http;
        private readonly ILogger _logger;
        private readonly Func<string, string?> _baseUrlResolver;
        private readonly Func<TimeSpan, CancellationToken, Task> _delay;
        private readonly Func<DateTime> _utcNow;
        private readonly TimeSpan _totalBudget;
        private readonly TimeSpan _attemptTimeout;

        internal ApiClient(
            ILogger logger,
            HttpClient? http = null,
            Func<string, string?>? baseUrlResolver = null,
            Func<TimeSpan, CancellationToken, Task>? delay = null,
            Func<DateTime>? utcNow = null,
            TimeSpan? totalBudget = null,
            TimeSpan? attemptTimeout = null)
        {
            _logger = logger;
            _http = http ?? SharedHttp;
            _baseUrlResolver = baseUrlResolver ?? DefaultBaseUrl;
            _delay = delay ?? ((d, ct) => Task.Delay(d, ct));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _totalBudget = totalBudget ?? DefaultTotalBudget;
            _attemptTimeout = attemptTimeout ?? DefaultAttemptTimeout;
        }

        private static HttpClient CreateDefaultHttpClient()
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                AllowAutoRedirect = false,
            };
            // Per-attempt timeouts are enforced with CancellationTokens.
            return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        }

        internal static string? DefaultBaseUrl(string environment)
        {
            switch ((environment ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "hml": return "https://api-hml.signdocs.com.br";
                case "prod": return "https://api.signdocs.com.br";
                default: return null;
            }
        }

        internal static void ClearTokenCache() => TokenCache.Clear();

        internal static string CacheKey(string clientId, string clientSecret, string environment)
        {
            // The secret takes part in the key (hashed) so a wrong/rotated secret never reuses
            // a token obtained with another one. Only the hash is kept in memory as the key.
            var material = $"{environment.Trim().ToLowerInvariant()}\n{clientId}\n{clientSecret}";
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)));
        }

        /// <summary>Resolves the base URL or returns an INVALID_INPUT outcome.</summary>
        internal bool TryResolve(string clientId, string clientSecret, string environment, bool requireCredentials, out string baseUrl, out Outcome error)
        {
            baseUrl = _baseUrlResolver(environment ?? string.Empty) ?? string.Empty;
            error = default;
            if (baseUrl.Length == 0)
            {
                error = Outcome.Fail(0, "INVALID_INPUT", "Environment must be 'hml' or 'prod'.");
                return false;
            }
            if (requireCredentials && (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret)))
            {
                error = Outcome.Fail(0, "INVALID_INPUT", "ClientId and ClientSecret are required.");
                return false;
            }
            return true;
        }

        // ── Token ──────────────────────────────────────────────────────────

        internal async Task<(Outcome outcome, CachedToken? token, bool fromCache)> GetTokenAsync(
            string clientId, string clientSecret, string environment, string baseUrl, bool forceRefresh, Stopwatch budget)
        {
            var key = CacheKey(clientId, clientSecret, environment);
            if (!forceRefresh && TokenCache.TryGetValue(key, out var cached) && cached.ExpiresAtUtc - TokenRefreshSkew > _utcNow())
            {
                return (Outcome.Ok(200), cached, true);
            }

            var form = new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId.Trim(),
                ["client_secret"] = clientSecret,
            };

            var resp = await SendWithRetryAsync(
                () => new HttpRequestMessage(HttpMethod.Post, baseUrl + "/oauth2/token") { Content = new FormUrlEncodedContent(form) },
                budget, isTokenCall: true).ConfigureAwait(false);

            if (!resp.Outcome.Success)
            {
                var o = resp.Outcome;
                if (o.HttpStatus == 400 || o.HttpStatus == 401)
                {
                    o.ErrorCode = "AUTH_FAILED";
                    if (o.ErrorDetail.Length == 0) o.ErrorDetail = "The API rejected the client credentials (check ClientId, ClientSecret and Environment).";
                }
                TokenCache.TryRemove(key, out _);
                return (o, null, false);
            }

            var accessToken = Json.Str(resp.Body, "access_token");
            if (accessToken.Length == 0)
            {
                return (Outcome.Fail(resp.Outcome.HttpStatus, "INVALID_RESPONSE", "Token response without access_token."), null, false);
            }
            var expiresIn = Json.Int(resp.Body, "expires_in");
            if (expiresIn <= 0) expiresIn = 300;
            var token = new CachedToken
            {
                AccessToken = accessToken,
                TokenType = Json.Str(resp.Body, "token_type") is { Length: > 0 } tt ? tt : "Bearer",
                Scope = Json.Str(resp.Body, "scope"),
                ExpiresAtUtc = _utcNow().AddSeconds(expiresIn),
            };
            TokenCache[key] = token;
            return (Outcome.Ok(resp.Outcome.HttpStatus), token, false);
        }

        // ── Authenticated JSON call ────────────────────────────────────────

        internal async Task<ApiResponse> CallAsync(
            string action, string clientId, string clientSecret, string environment,
            HttpMethod method, string path, JsonNode? body, string? idempotencyKey, Stopwatch? budget = null)
        {
            budget ??= Stopwatch.StartNew();
            if (!TryResolve(clientId, clientSecret, environment, true, out var baseUrl, out var invalid))
            {
                return new ApiResponse { Outcome = invalid };
            }

            ApiResponse? last = null;
            for (var authAttempt = 0; authAttempt < 2; authAttempt++)
            {
                var (tokenOutcome, token, fromCache) = await GetTokenAsync(clientId, clientSecret, environment, baseUrl, forceRefresh: authAttempt > 0, budget).ConfigureAwait(false);
                if (!tokenOutcome.Success || token is null)
                {
                    Log(action, environment, tokenOutcome, budget);
                    return new ApiResponse { Outcome = tokenOutcome };
                }

                var bodyText = body?.ToJsonString();
                last = await SendWithRetryAsync(() =>
                {
                    var req = new HttpRequestMessage(method, baseUrl + path);
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
                    if (!string.IsNullOrEmpty(idempotencyKey)) req.Headers.TryAddWithoutValidation("X-Idempotency-Key", idempotencyKey);
                    if (bodyText != null) req.Content = new StringContent(bodyText, Encoding.UTF8, "application/json");
                    return req;
                }, budget, isTokenCall: false).ConfigureAwait(false);

                // A cached token may have been revoked/rotated: refresh once and retry.
                if (last.Outcome.HttpStatus == 401 && fromCache)
                {
                    TokenCache.TryRemove(CacheKey(clientId, clientSecret, environment), out _);
                    continue;
                }
                break;
            }

            Log(action, environment, last!.Outcome, budget);
            return last;
        }

        private void Log(string action, string environment, Outcome outcome, Stopwatch budget)
        {
            // Never log credentials, tokens, client secrets, documents or personal data.
            if (outcome.Success)
            {
                _logger.LogInformation("SignDocsBrasil {Action} env={Environment} status={HttpStatus} in {ElapsedMs} ms",
                    action, environment, outcome.HttpStatus, budget.ElapsedMilliseconds);
            }
            else
            {
                _logger.LogWarning("SignDocsBrasil {Action} env={Environment} failed: status={HttpStatus} code={ErrorCode} in {ElapsedMs} ms",
                    action, environment, outcome.HttpStatus, outcome.ErrorCode, budget.ElapsedMilliseconds);
            }
        }

        // ── Pre-signed download (no Authorization header) ──────────────────

        internal async Task<Download> DownloadAsync(string action, string url, Stopwatch? budget = null)
        {
            budget ??= Stopwatch.StartNew();
            if (!Uri.TryCreate(url ?? string.Empty, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                return new Download { Outcome = Outcome.Fail(0, "INVALID_INPUT", "The download URL must be an absolute HTTPS URL.") };
            }

            var attempt = 0;
            while (true)
            {
                attempt++;
                var remaining = _totalBudget - budget.Elapsed;
                if (remaining <= TimeSpan.Zero)
                {
                    return new Download { Outcome = Outcome.Fail(0, "TIMEOUT", "Time budget exhausted before the download finished.", retryable: true) };
                }
                using var cts = new CancellationTokenSource(Min(remaining, _attemptTimeout));
                try
                {
                    // Pre-signed (S3) URLs carry their own signature: an Authorization header
                    // would make S3 reject the request, so none is sent here.
                    using var req = new HttpRequestMessage(HttpMethod.Get, uri);
                    req.Headers.UserAgent.ParseAdd(UserAgent);
                    using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
                    var status = (int)resp.StatusCode;
                    if (resp.IsSuccessStatusCode)
                    {
                        var declared = resp.Content.Headers.ContentLength;
                        if (declared.HasValue && declared.Value > MaxOutputBytes)
                        {
                            return new Download { Outcome = TooLarge(status, declared.Value) };
                        }
                        await using var stream = await resp.Content.ReadAsStreamAsync(cts.Token).ConfigureAwait(false);
                        using var ms = new MemoryStream();
                        var buffer = new byte[81920];
                        int read;
                        while ((read = await stream.ReadAsync(buffer, cts.Token).ConfigureAwait(false)) > 0)
                        {
                            ms.Write(buffer, 0, read);
                            if (ms.Length > MaxOutputBytes) return new Download { Outcome = TooLarge(status, ms.Length) };
                        }
                        var download = new Download
                        {
                            Outcome = Outcome.Ok(status),
                            Content = ms.ToArray(),
                            ContentType = resp.Content.Headers.ContentType?.MediaType ?? "application/octet-stream",
                        };
                        _logger.LogInformation("SignDocsBrasil {Action} download status={HttpStatus} bytes={Bytes} in {ElapsedMs} ms",
                            action, status, download.Content.Length, budget.ElapsedMilliseconds);
                        return download;
                    }

                    var transient = IsTransient(status) || status == 500;
                    if (transient && attempt < MaxAttempts && await BackoffAsync(attempt, RetryAfter(resp), budget).ConfigureAwait(false))
                    {
                        continue;
                    }
                    var detail = status == 403
                        ? "The pre-signed URL was rejected (it expires after about 1 hour). Request a new one."
                        : $"Download failed with HTTP {status}.";
                    return new Download { Outcome = Outcome.Fail(status, CodeFor(status), detail, retryable: transient, retryAfterSeconds: RetryAfterSeconds(resp)) };
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException || ex is IOException)
                {
                    var isTimeout = ex is OperationCanceledException;
                    if (attempt < MaxAttempts && await BackoffAsync(attempt, null, budget).ConfigureAwait(false)) continue;
                    _logger.LogWarning("SignDocsBrasil {Action} download failed: {ErrorKind}", action, isTimeout ? "timeout" : "network");
                    return new Download { Outcome = Outcome.Fail(0, isTimeout ? "TIMEOUT" : "NETWORK_ERROR", isTimeout ? "The download timed out." : "Network error while downloading the document.", retryable: true) };
                }
            }
        }

        private static Outcome TooLarge(int status, long size) => Outcome.Fail(status, "PAYLOAD_TOO_LARGE",
            $"The document has {size} bytes, above the 5.5 MB ODC custom code payload limit. Use DocumentFile.DownloadUrl to let the browser download it instead.");

        // ── Core send/retry loop ───────────────────────────────────────────

        private async Task<ApiResponse> SendWithRetryAsync(Func<HttpRequestMessage> factory, Stopwatch budget, bool isTokenCall)
        {
            var attempt = 0;
            while (true)
            {
                attempt++;
                var remaining = _totalBudget - budget.Elapsed;
                if (remaining <= TimeSpan.Zero)
                {
                    return new ApiResponse { Outcome = Outcome.Fail(0, "TIMEOUT", "Time budget exhausted (ODC limits custom code to 95 s).", retryable: true) };
                }

                using var cts = new CancellationTokenSource(Min(remaining, _attemptTimeout));
                try
                {
                    using var req = factory();
                    req.Headers.UserAgent.ParseAdd(UserAgent);
                    req.Headers.Accept.ParseAdd("application/json");
                    using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, cts.Token).ConfigureAwait(false);
                    var status = (int)resp.StatusCode;
                    var text = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                    JsonNode? json = null;
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        try { json = JsonNode.Parse(text); } catch (JsonException) { json = null; }
                    }

                    if (resp.IsSuccessStatusCode)
                    {
                        if (json is null && status != 204)
                        {
                            return new ApiResponse { Outcome = Outcome.Fail(status, "INVALID_RESPONSE", "The API returned a non-JSON success response.") };
                        }
                        return new ApiResponse { Outcome = Outcome.Ok(status), Body = json };
                    }

                    if (IsTransient(status) && attempt < MaxAttempts && await BackoffAsync(attempt, RetryAfter(resp), budget).ConfigureAwait(false))
                    {
                        continue;
                    }

                    return new ApiResponse { Outcome = ProblemOutcome(status, json, RetryAfterSeconds(resp)), Body = json };
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException || ex is IOException)
                {
                    var isTimeout = ex is OperationCanceledException;
                    // Requests are safe to repeat: GETs, cancels (idempotent server-side), token
                    // calls, and creates always carry an X-Idempotency-Key.
                    if (attempt < MaxAttempts && await BackoffAsync(attempt, null, budget).ConfigureAwait(false)) continue;
                    return new ApiResponse
                    {
                        Outcome = Outcome.Fail(0, isTimeout ? "TIMEOUT" : "NETWORK_ERROR",
                            isTimeout ? "The SignDocs API did not answer in time." : "Network error calling the SignDocs API.",
                            retryable: true),
                    };
                }
            }
        }

        /// <summary>Waits before the next attempt. Returns false when the wait does not fit in the budget.</summary>
        private async Task<bool> BackoffAsync(int attempt, TimeSpan? retryAfter, Stopwatch budget)
        {
            var wait = retryAfter ?? TimeSpan.FromMilliseconds(Math.Min(8000, 1000 * Math.Pow(2, attempt - 1)) + Random.Shared.Next(0, 250));
            if (wait < TimeSpan.Zero) wait = TimeSpan.Zero;
            // Leave room for at least a short attempt after waiting.
            if (budget.Elapsed + wait + TimeSpan.FromSeconds(5) > _totalBudget) return false;
            await _delay(wait, CancellationToken.None).ConfigureAwait(false);
            return true;
        }

        internal static bool IsTransient(int status) => status == 429 || status == 502 || status == 503 || status == 504;

        private static TimeSpan? RetryAfter(HttpResponseMessage resp)
        {
            var ra = resp.Headers.RetryAfter;
            if (ra == null) return null;
            if (ra.Delta.HasValue) return ra.Delta.Value;
            if (ra.Date.HasValue) return ra.Date.Value - DateTimeOffset.UtcNow;
            return null;
        }

        private static int RetryAfterSeconds(HttpResponseMessage resp)
        {
            var ra = RetryAfter(resp);
            return ra.HasValue ? (int)Math.Max(0, Math.Ceiling(ra.Value.TotalSeconds)) : 0;
        }

        private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

        internal static string CodeFor(int status) => status switch
        {
            400 => "BAD_REQUEST",
            401 => "UNAUTHORIZED",
            403 => "FORBIDDEN",
            404 => "NOT_FOUND",
            409 => "CONFLICT",
            422 => "UNPROCESSABLE_ENTITY",
            429 => "RATE_LIMITED",
            503 => "SERVICE_UNAVAILABLE",
            >= 500 => "SERVER_ERROR",
            _ => "HTTP_ERROR",
        };

        /// <summary>Maps an RFC 7807 problem (or any error body) to an Outcome.</summary>
        internal static Outcome ProblemOutcome(int status, JsonNode? problem, int retryAfterSeconds)
        {
            var code = Json.Str(problem, "code");
            var detail = Json.Str(problem, "detail");
            var title = Json.Str(problem, "title");
            if (detail.Length == 0) detail = Json.Str(problem, "message");
            if (detail.Length == 0) detail = Json.Str(problem, "error_description");
            if (detail.Length == 0) detail = title.Length > 0 ? title : $"HTTP {status}";
            var retryable = Json.Bool(problem, "retryable") || IsTransient(status);
            return Outcome.Fail(status, code.Length > 0 ? code : CodeFor(status), detail, title, retryable, retryAfterSeconds);
        }
    }

    /// <summary>Tolerant JSON readers (missing/null values become OutSystems defaults).</summary>
    internal static class Json
    {
        /// <summary>OutSystems NullDate.</summary>
        internal static readonly DateTime NullDate = new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static JsonNode? Get(JsonNode? node, string name)
            => node is JsonObject obj && obj.TryGetPropertyValue(name, out var v) ? v : null;

        internal static string Str(JsonNode? node, string name)
        {
            var v = Get(node, name);
            if (v is JsonValue jv)
            {
                if (jv.TryGetValue<string>(out var s)) return s ?? string.Empty;
                return jv.ToJsonString();
            }
            return string.Empty;
        }

        internal static int Int(JsonNode? node, string name)
        {
            if (Get(node, name) is JsonValue jv)
            {
                if (jv.TryGetValue<int>(out var i)) return i;
                if (jv.TryGetValue<long>(out var l)) return (int)Math.Clamp(l, int.MinValue, int.MaxValue);
                if (jv.TryGetValue<double>(out var d)) return (int)d;
                if (jv.TryGetValue<string>(out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var p)) return p;
            }
            return 0;
        }

        internal static bool Bool(JsonNode? node, string name)
            => Get(node, name) is JsonValue jv && jv.TryGetValue<bool>(out var b) && b;

        internal static DateTime Date(JsonNode? node, string name)
        {
            var s = Str(node, name);
            if (s.Length > 0 && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
            {
                return dto.UtcDateTime;
            }
            return NullDate;
        }

        internal static JsonArray? Arr(JsonNode? node, string name) => Get(node, name) as JsonArray;
    }
}
