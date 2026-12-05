using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SignDocsBrasil.OutSystems.Internal;

namespace SignDocsBrasil.OutSystems.Tests
{
    internal sealed class RecordedRequest
    {
        public HttpMethod Method = HttpMethod.Get;
        public Uri Uri = new Uri("http://invalid");
        public string? Authorization;
        public string? UserAgent;
        public string? IdempotencyKey;
        public string? ContentType;
        public string Body = string.Empty;
    }

    /// <summary>Fake HttpMessageHandler: records every request and answers with a routing function.</summary>
    internal sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<RecordedRequest, int, HttpResponseMessage> _responder;
        public readonly List<RecordedRequest> Requests = new();

        public FakeHandler(Func<RecordedRequest, int, HttpResponseMessage> responder) => _responder = responder;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var rec = new RecordedRequest
            {
                Method = request.Method,
                Uri = request.RequestUri!,
                Authorization = request.Headers.Authorization?.ToString(),
                UserAgent = request.Headers.UserAgent.ToString(),
                IdempotencyKey = request.Headers.TryGetValues("X-Idempotency-Key", out var v) ? v.Single() : null,
                ContentType = request.Content?.Headers.ContentType?.MediaType,
                Body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken),
            };
            Requests.Add(rec);
            return _responder(rec, Requests.Count);
        }

        public static HttpResponseMessage Json(HttpStatusCode status, string json, Action<HttpResponseMessage>? configure = null)
        {
            var r = new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, status >= HttpStatusCode.BadRequest ? "application/problem+json" : "application/json") };
            configure?.Invoke(r);
            return r;
        }

        public static HttpResponseMessage Bytes(byte[] content, string contentType)
        {
            var r = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
            r.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
            return r;
        }

        public static HttpResponseMessage Token(int expiresIn = 3600) => Json(HttpStatusCode.OK,
            "{\"access_token\":\"tok-" + Guid.NewGuid().ToString("N") + "\",\"token_type\":\"Bearer\",\"expires_in\":" + expiresIn + ",\"scope\":\"transactions:read transactions:write\"}");
    }

    internal static class Factory
    {
        public const string Hml = "https://api-hml.test";
        public const string Prod = "https://api.test";

        public static (SignDocsBrasil lib, FakeHandler handler, List<TimeSpan> delays) Create(
            Func<RecordedRequest, int, HttpResponseMessage> responder, long nowUnix = 1765000000, TimeSpan? budget = null)
        {
            ApiClient.ClearTokenCache();
            var handler = new FakeHandler(responder);
            var delays = new List<TimeSpan>();
            ILogger logger = NullLogger.Instance;
            var api = new ApiClient(
                logger,
                new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan },
                env => env == "hml" ? Hml : env == "prod" ? Prod : null,
                (d, ct) => { delays.Add(d); return Task.CompletedTask; },
                totalBudget: budget);
            return (new SignDocsBrasil(logger, api, () => nowUnix), handler, delays);
        }
    }
}
