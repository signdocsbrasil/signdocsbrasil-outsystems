using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using SignDocsBrasil.OutSystems.Internal;
using SignDocsBrasil.OutSystems.Structures;

namespace SignDocsBrasil.OutSystems
{
    /// <summary>
    /// Implementation of <see cref="ISignDocsBrasil"/>. Stateless by design (ODC external
    /// libraries must not keep state between calls); the only static data is a best-effort
    /// token cache and the shared HttpClient.
    /// </summary>
    public class SignDocsBrasil : ISignDocsBrasil
    {
        private readonly ILogger _logger;
        private readonly ApiClient _api;
        private readonly Func<long> _nowUnix;

        /// <summary>Constructor used by the ODC runtime, which injects the ILogger (logs show in ODC Portal).</summary>
        public SignDocsBrasil(ILogger logger)
            : this(logger, new ApiClient(logger), () => DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        {
        }

        /// <summary>Test constructor.</summary>
        internal SignDocsBrasil(ILogger logger, ApiClient api, Func<long> nowUnix)
        {
            _logger = logger;
            _api = api;
            _nowUnix = nowUnix;
        }

        // OSActions are synchronous; each blocks once on its async implementation.
        private static T Run<T>(Func<Task<T>> f) => Task.Run(f).GetAwaiter().GetResult();

        // ── Diagnostics ────────────────────────────────────────────────────

        public Outcome GetAccessToken(string clientId, string clientSecret, string environment, out AccessTokenInfo tokenInfo)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.GetAccessToken");
            tokenInfo = new AccessTokenInfo { TokenType = string.Empty, Scope = string.Empty, ExpiresAt = Json.NullDate };
            if (!_api.TryResolve(clientId, clientSecret, environment, true, out var baseUrl, out var invalid)) return invalid;

            var (outcome, token, fromCache) = Run(() => _api.GetTokenAsync(clientId, clientSecret, environment, baseUrl, false, Stopwatch.StartNew()));
            if (outcome.Success && token != null)
            {
                tokenInfo = new AccessTokenInfo { TokenType = token.TokenType, Scope = token.Scope, ExpiresAt = token.ExpiresAtUtc, FromCache = fromCache };
            }
            _logger.LogInformation("SignDocsBrasil GetAccessToken env={Environment} success={Success} fromCache={FromCache}", environment, outcome.Success, fromCache);
            return outcome;
        }

        // ── Signing sessions ───────────────────────────────────────────────

        public Outcome CreateSigningSession(string clientId, string clientSecret, string environment, SigningSessionRequest request, string idempotencyKey, out SigningSession session)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.CreateSigningSession");
            session = EmptySession();

            var error = Validate.Signer(request.Signer) ?? Validate.Required(request.PolicyProfile, "PolicyProfile");
            if (error != null) return Outcome.Fail(0, "INVALID_INPUT", error);
            if (request.ExpiresInMinutes != 0 && (request.ExpiresInMinutes < 5 || request.ExpiresInMinutes > 1440))
                return Outcome.Fail(0, "INVALID_INPUT", "ExpiresInMinutes must be between 5 and 1440 (or 0 for the default).");

            var body = new JsonObject
            {
                ["purpose"] = Text.Or(request.Purpose, "DOCUMENT_SIGNATURE"),
                ["policy"] = new JsonObject { ["profile"] = request.PolicyProfile.Trim() },
                ["signer"] = Payload.Signer(request.Signer),
            };
            Payload.AddDocument(body, request.DocumentContent, request.DocumentFilename);
            Payload.AddOwner(body, request.OwnerName, request.OwnerEmail);
            if (request.ExpiresInMinutes > 0) body["expiresInMinutes"] = request.ExpiresInMinutes;
            Payload.AddText(body, "locale", request.Locale);
            Payload.AddText(body, "returnUrl", request.ReturnUrl);
            Payload.AddText(body, "cancelUrl", request.CancelUrl);
            Payload.AddList(body, "deliverVia", request.DeliverVia);
            Payload.AddMetadata(body, request.Metadata);

            var resp = Run(() => _api.CallAsync("CreateSigningSession", clientId, clientSecret, environment, HttpMethod.Post, "/v1/signing-sessions", body, Text.IdempotencyKey(idempotencyKey)));
            if (resp.Outcome.Success)
            {
                var b = resp.Body;
                var url = Json.Str(b, "url");
                var secret = Json.Str(b, "clientSecret");
                session = new SigningSession
                {
                    SessionId = Json.Str(b, "sessionId"),
                    TransactionId = Json.Str(b, "transactionId"),
                    Status = Json.Str(b, "status"),
                    Url = url,
                    ClientSecret = secret,
                    SignerLink = Text.SignerLink(url, secret),
                    ExpiresAt = Json.Date(b, "expiresAt"),
                    CreatedAt = Json.Date(b, "createdAt"),
                    InviteSent = Json.Bool(b, "inviteSent"),
                    WhatsappInviteSent = Json.Bool(b, "whatsappInviteSent"),
                };
            }
            return resp.Outcome;
        }

        public Outcome GetSigningSessionStatus(string clientId, string clientSecret, string environment, string sessionId, out SigningSessionStatus status)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.GetSigningSessionStatus");
            status = new SigningSessionStatus { SessionId = string.Empty, TransactionId = string.Empty, Status = string.Empty, CompletedAt = Json.NullDate, EvidenceId = string.Empty };
            var error = Validate.Required(sessionId, "SessionId");
            if (error != null) return Outcome.Fail(0, "INVALID_INPUT", error);

            var resp = Run(() => _api.CallAsync("GetSigningSessionStatus", clientId, clientSecret, environment, HttpMethod.Get, $"/v1/signing-sessions/{Text.Seg(sessionId)}/status", null, null));
            if (resp.Outcome.Success)
            {
                var b = resp.Body;
                status = new SigningSessionStatus
                {
                    SessionId = Json.Str(b, "sessionId"),
                    TransactionId = Json.Str(b, "transactionId"),
                    Status = Json.Str(b, "status"),
                    CompletedAt = Json.Date(b, "completedAt"),
                    EvidenceId = Json.Str(b, "evidenceId"),
                };
            }
            return resp.Outcome;
        }

        public Outcome CancelSigningSession(string clientId, string clientSecret, string environment, string sessionId, out CancelledSigningSession result)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.CancelSigningSession");
            result = new CancelledSigningSession { SessionId = string.Empty, TransactionId = string.Empty, Status = string.Empty, CancelledAt = Json.NullDate };
            var error = Validate.Required(sessionId, "SessionId");
            if (error != null) return Outcome.Fail(0, "INVALID_INPUT", error);

            var resp = Run(() => _api.CallAsync("CancelSigningSession", clientId, clientSecret, environment, HttpMethod.Post, $"/v1/signing-sessions/{Text.Seg(sessionId)}/cancel", null, null));
            if (resp.Outcome.Success)
            {
                var b = resp.Body;
                result = new CancelledSigningSession
                {
                    SessionId = Json.Str(b, "sessionId"),
                    TransactionId = Json.Str(b, "transactionId"),
                    Status = Json.Str(b, "status"),
                    CancelledAt = Json.Date(b, "cancelledAt"),
                };
            }
            return resp.Outcome;
        }

        public Outcome ResendSigningInvite(string clientId, string clientSecret, string environment, string sessionId, List<string> deliverVia, string idempotencyKey, out ResentInvite result)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.ResendSigningInvite");
            result = new ResentInvite { SessionId = string.Empty, TransactionId = string.Empty, ResentAt = Json.NullDate, To = string.Empty };
            var error = Validate.Required(sessionId, "SessionId");
            if (error != null) return Outcome.Fail(0, "INVALID_INPUT", error);

            JsonObject? body = null;
            if (deliverVia != null && deliverVia.Any(s => !string.IsNullOrWhiteSpace(s)))
            {
                body = new JsonObject();
                Payload.AddList(body, "deliverVia", deliverVia);
            }

            var resp = Run(() => _api.CallAsync("ResendSigningInvite", clientId, clientSecret, environment, HttpMethod.Post, $"/v1/signing-sessions/{Text.Seg(sessionId)}/resend-invite", body, Text.IdempotencyKey(idempotencyKey)));
            if (resp.Outcome.Success)
            {
                var b = resp.Body;
                result = new ResentInvite
                {
                    SessionId = Json.Str(b, "sessionId"),
                    TransactionId = Json.Str(b, "transactionId"),
                    ResentAt = Json.Date(b, "resentAt"),
                    To = Json.Str(b, "to"),
                    WhatsappInviteSent = Json.Bool(b, "whatsappInviteSent"),
                };
            }
            return resp.Outcome;
        }

        // ── Envelopes ──────────────────────────────────────────────────────

        public Outcome CreateEnvelope(string clientId, string clientSecret, string environment, EnvelopeRequest request, string idempotencyKey, out Envelope envelope)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.CreateEnvelope");
            envelope = new Envelope { EnvelopeId = string.Empty, Status = string.Empty, SigningMode = string.Empty, DocumentHash = string.Empty, CreatedAt = Json.NullDate, ExpiresAt = Json.NullDate };

            var mode = (request.SigningMode ?? string.Empty).Trim().ToUpperInvariant();
            if (mode != "PARALLEL" && mode != "SEQUENTIAL") return Outcome.Fail(0, "INVALID_INPUT", "SigningMode must be PARALLEL or SEQUENTIAL.");
            if (request.TotalSigners < 2 || request.TotalSigners > 100) return Outcome.Fail(0, "INVALID_INPUT", "TotalSigners must be between 2 and 100.");
            if (request.DocumentContent == null || request.DocumentContent.Length == 0) return Outcome.Fail(0, "INVALID_INPUT", "DocumentContent is required.");
            if (request.ExpiresInMinutes != 0 && (request.ExpiresInMinutes < 5 || request.ExpiresInMinutes > 10080))
                return Outcome.Fail(0, "INVALID_INPUT", "ExpiresInMinutes must be between 5 and 10080 (or 0 for the default).");

            var body = new JsonObject
            {
                ["signingMode"] = mode,
                ["totalSigners"] = request.TotalSigners,
            };
            Payload.AddDocument(body, request.DocumentContent, request.DocumentFilename);
            Payload.AddOwner(body, request.OwnerName, request.OwnerEmail);
            if (request.ExpiresInMinutes > 0) body["expiresInMinutes"] = request.ExpiresInMinutes;
            Payload.AddText(body, "locale", request.Locale);
            Payload.AddText(body, "returnUrl", request.ReturnUrl);
            Payload.AddText(body, "cancelUrl", request.CancelUrl);
            Payload.AddMetadata(body, request.Metadata);

            var resp = Run(() => _api.CallAsync("CreateEnvelope", clientId, clientSecret, environment, HttpMethod.Post, "/v1/envelopes", body, Text.IdempotencyKey(idempotencyKey)));
            if (resp.Outcome.Success)
            {
                var b = resp.Body;
                envelope = new Envelope
                {
                    EnvelopeId = Json.Str(b, "envelopeId"),
                    Status = Json.Str(b, "status"),
                    SigningMode = Json.Str(b, "signingMode"),
                    TotalSigners = Json.Int(b, "totalSigners"),
                    DocumentHash = Json.Str(b, "documentHash"),
                    SignerConfidentiality = Json.Bool(b, "signerConfidentiality"),
                    CreatedAt = Json.Date(b, "createdAt"),
                    ExpiresAt = Json.Date(b, "expiresAt"),
                };
            }
            return resp.Outcome;
        }

        public Outcome AddEnvelopeSigner(string clientId, string clientSecret, string environment, string envelopeId, EnvelopeSignerRequest request, string idempotencyKey, out EnvelopeSession session)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.AddEnvelopeSigner");
            session = new EnvelopeSession { SessionId = string.Empty, TransactionId = string.Empty, Status = string.Empty, Url = string.Empty, ClientSecret = string.Empty, SignerLink = string.Empty, ExpiresAt = Json.NullDate };

            var error = Validate.Required(envelopeId, "EnvelopeId") ?? Validate.Signer(request.Signer) ?? Validate.Required(request.PolicyProfile, "PolicyProfile");
            if (error == null && request.SignerIndex < 1) error = "SignerIndex must be 1 or greater.";
            if (error != null) return Outcome.Fail(0, "INVALID_INPUT", error);

            var body = new JsonObject
            {
                ["signerIndex"] = request.SignerIndex,
                ["policy"] = new JsonObject { ["profile"] = request.PolicyProfile.Trim() },
                ["signer"] = Payload.Signer(request.Signer),
            };
            Payload.AddText(body, "returnUrl", request.ReturnUrl);
            Payload.AddText(body, "cancelUrl", request.CancelUrl);
            Payload.AddList(body, "deliverVia", request.DeliverVia);
            Payload.AddMetadata(body, request.Metadata);

            var resp = Run(() => _api.CallAsync("AddEnvelopeSigner", clientId, clientSecret, environment, HttpMethod.Post, $"/v1/envelopes/{Text.Seg(envelopeId)}/sessions", body, Text.IdempotencyKey(idempotencyKey)));
            if (resp.Outcome.Success)
            {
                var b = resp.Body;
                var url = Json.Str(b, "url");
                var secret = Json.Str(b, "clientSecret");
                session = new EnvelopeSession
                {
                    SessionId = Json.Str(b, "sessionId"),
                    TransactionId = Json.Str(b, "transactionId"),
                    SignerIndex = Json.Int(b, "signerIndex"),
                    Status = Json.Str(b, "status"),
                    Url = url,
                    ClientSecret = secret,
                    SignerLink = Text.SignerLink(url, secret),
                    ExpiresAt = Json.Date(b, "expiresAt"),
                    InviteSent = Json.Bool(b, "inviteSent"),
                    WhatsappInviteSent = Json.Bool(b, "whatsappInviteSent"),
                };
            }
            return resp.Outcome;
        }

        public Outcome GetEnvelope(string clientId, string clientSecret, string environment, string envelopeId, out EnvelopeDetails envelope)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.GetEnvelope");
            envelope = new EnvelopeDetails
            {
                EnvelopeId = string.Empty, Status = string.Empty, SigningMode = string.Empty, DocumentHash = string.Empty, CombinedSignedPdfUrl = string.Empty,
                CreatedAt = Json.NullDate, UpdatedAt = Json.NullDate, ExpiresAt = Json.NullDate, Sessions = new List<EnvelopeSessionSummary>(),
            };
            var error = Validate.Required(envelopeId, "EnvelopeId");
            if (error != null) return Outcome.Fail(0, "INVALID_INPUT", error);

            var resp = Run(() => _api.CallAsync("GetEnvelope", clientId, clientSecret, environment, HttpMethod.Get, $"/v1/envelopes/{Text.Seg(envelopeId)}", null, null));
            if (resp.Outcome.Success)
            {
                var b = resp.Body;
                var sessions = new List<EnvelopeSessionSummary>();
                foreach (var s in Json.Arr(b, "sessions") ?? new JsonArray())
                {
                    sessions.Add(new EnvelopeSessionSummary
                    {
                        SessionId = Json.Str(s, "sessionId"),
                        TransactionId = Json.Str(s, "transactionId"),
                        SignerIndex = Json.Int(s, "signerIndex"),
                        SignerName = Json.Str(s, "signerName"),
                        Status = Json.Str(s, "status"),
                        CompletedAt = Json.Date(s, "completedAt"),
                        EvidenceId = Json.Str(s, "evidenceId"),
                    });
                }
                envelope = new EnvelopeDetails
                {
                    EnvelopeId = Json.Str(b, "envelopeId"),
                    Status = Json.Str(b, "status"),
                    SigningMode = Json.Str(b, "signingMode"),
                    TotalSigners = Json.Int(b, "totalSigners"),
                    AddedSessions = Json.Int(b, "addedSessions"),
                    CompletedSessions = Json.Int(b, "completedSessions"),
                    DocumentHash = Json.Str(b, "documentHash"),
                    CombinedSignedPdfUrl = Json.Str(b, "combinedSignedPdfUrl"),
                    CreatedAt = Json.Date(b, "createdAt"),
                    UpdatedAt = Json.Date(b, "updatedAt"),
                    ExpiresAt = Json.Date(b, "expiresAt"),
                    Sessions = sessions,
                };
            }
            return resp.Outcome;
        }

        public Outcome CancelEnvelope(string clientId, string clientSecret, string environment, string envelopeId, out CancelledEnvelope result)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.CancelEnvelope");
            result = new CancelledEnvelope { EnvelopeId = string.Empty, Status = string.Empty };
            var error = Validate.Required(envelopeId, "EnvelopeId");
            if (error != null) return Outcome.Fail(0, "INVALID_INPUT", error);

            var resp = Run(() => _api.CallAsync("CancelEnvelope", clientId, clientSecret, environment, HttpMethod.Post, $"/v1/envelopes/{Text.Seg(envelopeId)}/cancel", null, null));
            if (resp.Outcome.Success)
            {
                var b = resp.Body;
                result = new CancelledEnvelope
                {
                    EnvelopeId = Json.Str(b, "envelopeId"),
                    Status = Json.Str(b, "status"),
                    CancelledCount = Json.Int(b, "cancelledCount"),
                    PreservedSignedCount = Json.Int(b, "preservedSignedCount"),
                    AlreadyCancelled = Json.Bool(b, "alreadyCancelled"),
                };
            }
            return resp.Outcome;
        }

        // ── Documents ──────────────────────────────────────────────────────

        public Outcome GetCombinedDocument(string clientId, string clientSecret, string environment, string envelopeId, out DocumentFile document)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.GetCombinedDocument");
            document = EmptyDocument();
            var error = Validate.Required(envelopeId, "EnvelopeId");
            if (error != null) return Outcome.Fail(0, "INVALID_INPUT", error);

            var budget = Stopwatch.StartNew();
            var resp = Run(() => _api.CallAsync("GetCombinedDocument", clientId, clientSecret, environment, HttpMethod.Post, $"/v1/envelopes/{Text.Seg(envelopeId)}/combined-stamp", null, null, budget));
            if (!resp.Outcome.Success) return resp.Outcome;

            var url = Json.Str(resp.Body, "downloadUrl");
            if (url.Length == 0) return Outcome.Fail(resp.Outcome.HttpStatus, "INVALID_RESPONSE", "combined-stamp response without downloadUrl.");

            var dl = Run(() => _api.DownloadAsync("GetCombinedDocument", url, budget));
            document = new DocumentFile
            {
                Content = dl.Content,
                FileName = $"envelope-{Text.SafeFileName(envelopeId)}-assinado.pdf",
                ContentType = dl.Outcome.Success ? dl.ContentType : string.Empty,
                SizeBytes = dl.Content.LongLength,
                DownloadUrl = url,
                SignerCount = Json.Int(resp.Body, "signerCount"),
            };
            return dl.Outcome;
        }

        public Outcome DownloadSignedDocument(string clientId, string clientSecret, string environment, string transactionId, string presignedUrl, out DocumentFile document)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.DownloadSignedDocument");
            document = EmptyDocument();
            var hasTx = !string.IsNullOrWhiteSpace(transactionId);
            var hasUrl = !string.IsNullOrWhiteSpace(presignedUrl);
            if (hasTx == hasUrl) return Outcome.Fail(0, "INVALID_INPUT", "Give exactly one of TransactionId or PresignedUrl.");

            var budget = Stopwatch.StartNew();
            string url;
            string fileName;
            if (hasTx)
            {
                var resp = Run(() => _api.CallAsync("DownloadSignedDocument", clientId, clientSecret, environment, HttpMethod.Get, $"/v1/transactions/{Text.Seg(transactionId)}/download", null, null, budget));
                if (!resp.Outcome.Success) return resp.Outcome;
                var signed = Json.Str(resp.Body, "signedUrl");
                var p7s = Json.Str(resp.Body, "signatureUrl");
                url = signed.Length > 0 ? signed : p7s;
                if (url.Length == 0)
                {
                    return Outcome.Fail(resp.Outcome.HttpStatus, "NOT_FOUND", "No signed document is available for this transaction yet (it must be COMPLETED).");
                }
                fileName = signed.Length > 0 ? $"{Text.SafeFileName(transactionId)}-assinado.pdf" : $"{Text.SafeFileName(transactionId)}.p7s";
            }
            else
            {
                url = presignedUrl.Trim();
                fileName = Text.FileNameFromUrl(url);
            }

            var dl = Run(() => _api.DownloadAsync("DownloadSignedDocument", url, budget));
            document = new DocumentFile
            {
                Content = dl.Content,
                FileName = fileName,
                ContentType = dl.Outcome.Success ? dl.ContentType : string.Empty,
                SizeBytes = dl.Content.LongLength,
                DownloadUrl = url,
            };
            return dl.Outcome;
        }

        // ── Webhooks ───────────────────────────────────────────────────────

        public bool VerifyWebhookSignature(string webhookSecret, string signatureHeader, string timestampHeader, string rawBody, int toleranceSeconds = 300)
        {
            using var activity = Activity.Current?.Source.StartActivity("SignDocsBrasil.VerifyWebhookSignature");
            if (string.IsNullOrEmpty(webhookSecret) || string.IsNullOrEmpty(signatureHeader)) return false;
            var tolerance = toleranceSeconds > 0 ? toleranceSeconds : WebhookVerifier.DefaultToleranceSeconds;
            var valid = WebhookVerifier.Verify(rawBody ?? string.Empty, signatureHeader, timestampHeader ?? string.Empty, webhookSecret, tolerance, _nowUnix());
            if (!valid) _logger.LogWarning("SignDocsBrasil VerifyWebhookSignature rejected a delivery (bad signature or stale timestamp).");
            return valid;
        }

        // ── Helpers ────────────────────────────────────────────────────────

        private static SigningSession EmptySession() => new SigningSession
        {
            SessionId = string.Empty, TransactionId = string.Empty, Status = string.Empty, Url = string.Empty,
            ClientSecret = string.Empty, SignerLink = string.Empty, ExpiresAt = Json.NullDate, CreatedAt = Json.NullDate,
        };

        private static DocumentFile EmptyDocument() => new DocumentFile
        {
            Content = Array.Empty<byte>(), FileName = string.Empty, ContentType = string.Empty, DownloadUrl = string.Empty,
        };
    }
}
