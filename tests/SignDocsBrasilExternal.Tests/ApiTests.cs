using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using SignDocsBrasil.OutSystems.Structures;
using Xunit;

// The token cache is static (by design), so tests must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace SignDocsBrasil.OutSystems.Tests
{
    public class ApiTests
    {
        private const string Cid = "client-id";
        private const string Csec = "client-secret";

        private static SigningSessionRequest SessionRequest(string? ownerEmail = null) => new SigningSessionRequest
        {
            PolicyProfile = "CLICK_ONLY",
            Signer = new Signer { Name = "Maria Teste", UserExternalId = "u-1", Cpf = "529.982.247-25", Email = "maria@example.com" },
            DocumentContent = Encoding.ASCII.GetBytes("%PDF-1.4 fake"),
            DocumentFilename = "contrato.pdf",
            OwnerName = ownerEmail == null ? "" : "Dono",
            OwnerEmail = ownerEmail ?? "",
            ExpiresInMinutes = 0,
            DeliverVia = new List<string>(),
            Metadata = new List<MetadataEntry>(),
        };

        private const string SessionJson = "{\"sessionId\":\"ss_1\",\"transactionId\":\"tx_1\",\"status\":\"ACTIVE\",\"url\":\"https://sign.signdocs.com.br/s/ss_1\",\"clientSecret\":\"ss_secret_a+b/c=\",\"expiresAt\":\"2026-12-05T13:00:00Z\",\"createdAt\":\"2026-12-05T12:00:00Z\"}";

        // ── Token flow ─────────────────────────────────────────────────────

        [Fact]
        public void Token_is_requested_with_client_credentials_form_and_cached()
        {
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.OK, "{\"sessionId\":\"ss_1\",\"transactionId\":\"tx_1\",\"status\":\"ACTIVE\"}"));

            var o1 = lib.GetSigningSessionStatus(Cid, Csec, "hml", "ss_1", out var s1);
            var o2 = lib.GetSigningSessionStatus(Cid, Csec, "hml", "ss_1", out _);

            Assert.True(o1.Success);
            Assert.True(o2.Success);
            Assert.Equal("ACTIVE", s1.Status);
            Assert.Equal(1, h.Requests.Count(r => r.Uri.AbsolutePath == "/oauth2/token"));
            var tokenReq = h.Requests.First();
            Assert.Equal(Factory.Hml + "/oauth2/token", tokenReq.Uri.ToString());
            Assert.Equal("application/x-www-form-urlencoded", tokenReq.ContentType);
            Assert.Contains("grant_type=client_credentials", tokenReq.Body);
            Assert.Contains("client_id=client-id", tokenReq.Body);
            Assert.Contains("client_secret=client-secret", tokenReq.Body);
            Assert.Null(tokenReq.Authorization);
            Assert.All(h.Requests.Skip(1), r => Assert.StartsWith("Bearer tok-", r.Authorization));
        }

        [Fact]
        public void Token_cache_is_keyed_by_environment_and_credentials()
        {
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.OK, "{\"sessionId\":\"ss_1\",\"transactionId\":\"tx_1\",\"status\":\"ACTIVE\"}"));

            lib.GetSigningSessionStatus(Cid, Csec, "hml", "ss_1", out _);
            lib.GetSigningSessionStatus(Cid, Csec, "prod", "ss_1", out _);
            lib.GetSigningSessionStatus(Cid, "other-secret", "hml", "ss_1", out _);

            Assert.Equal(3, h.Requests.Count(r => r.Uri.AbsolutePath == "/oauth2/token"));
            Assert.Contains(h.Requests, r => r.Uri.ToString() == Factory.Prod + "/oauth2/token");
        }

        [Fact]
        public void GetAccessToken_reports_cache_and_never_returns_the_token()
        {
            var (lib, _, _) = Factory.Create((r, n) => FakeHandler.Token(3600));
            var o1 = lib.GetAccessToken(Cid, Csec, "hml", out var t1);
            var o2 = lib.GetAccessToken(Cid, Csec, "hml", out var t2);

            Assert.True(o1.Success);
            Assert.False(t1.FromCache);
            Assert.True(t2.FromCache);
            Assert.Equal("Bearer", t1.TokenType);
            Assert.Contains("transactions:write", t1.Scope);
            Assert.True(t1.ExpiresAt > DateTime.UtcNow.AddMinutes(50));
            Assert.DoesNotContain(typeof(AccessTokenInfo).GetFields(), f => f.Name.Contains("Access", StringComparison.OrdinalIgnoreCase) || f.Name == "Token");
        }

        [Fact]
        public void Bad_credentials_map_to_AUTH_FAILED_without_throwing()
        {
            var (lib, h, _) = Factory.Create((r, n) => FakeHandler.Json(HttpStatusCode.Unauthorized,
                "{\"type\":\"https://api.signdocs.com.br/errors/unauthorized\",\"title\":\"Unauthorized\",\"status\":401,\"detail\":\"Invalid client credentials\"}"));

            var o = lib.CreateSigningSession(Cid, Csec, "hml", SessionRequest(), "", out var s);

            Assert.False(o.Success);
            Assert.Equal(401, o.HttpStatus);
            Assert.Equal("AUTH_FAILED", o.ErrorCode);
            Assert.Equal("Invalid client credentials", o.ErrorDetail);
            Assert.Single(h.Requests); // no API call after a failed token
            Assert.Equal(string.Empty, s.SessionId);
            Assert.Equal(string.Empty, s.ClientSecret);
        }

        [Fact]
        public void Revoked_cached_token_is_refreshed_once_on_401()
        {
            var apiCalls = 0;
            var (lib, h, _) = Factory.Create((r, n) =>
            {
                if (r.Uri.AbsolutePath == "/oauth2/token") return FakeHandler.Token();
                apiCalls++;
                return apiCalls == 2
                    ? FakeHandler.Json(HttpStatusCode.Unauthorized, "{\"type\":\"x\",\"title\":\"Unauthorized\",\"status\":401}")
                    : FakeHandler.Json(HttpStatusCode.OK, "{\"sessionId\":\"ss_1\",\"transactionId\":\"tx_1\",\"status\":\"ACTIVE\"}");
            });

            Assert.True(lib.GetSigningSessionStatus(Cid, Csec, "hml", "ss_1", out _).Success);
            var o = lib.GetSigningSessionStatus(Cid, Csec, "hml", "ss_1", out _); // cached token -> 401 -> refresh -> OK
            Assert.True(o.Success);
            Assert.Equal(2, h.Requests.Count(r => r.Uri.AbsolutePath == "/oauth2/token"));
        }

        [Fact]
        public void Invalid_environment_and_missing_credentials_are_INVALID_INPUT()
        {
            var (lib, h, _) = Factory.Create((r, n) => FakeHandler.Token());
            var o1 = lib.GetSigningSessionStatus(Cid, Csec, "staging", "ss_1", out _);
            var o2 = lib.GetSigningSessionStatus("", Csec, "hml", "ss_1", out _);
            Assert.Equal("INVALID_INPUT", o1.ErrorCode);
            Assert.Equal(0, o1.HttpStatus);
            Assert.Equal("INVALID_INPUT", o2.ErrorCode);
            Assert.Empty(h.Requests);
        }

        // ── Create session: payload, idempotency, owner rule ───────────────

        [Fact]
        public void CreateSigningSession_sends_expected_body_and_idempotency_key()
        {
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.Created, SessionJson));

            var key = "5f0b6c2e-1d7a-4e8f-9a51-0f3c2b8d7e61";
            var o = lib.CreateSigningSession(Cid, Csec, "hml", SessionRequest(), key, out var s);

            Assert.True(o.Success);
            Assert.Equal(201, o.HttpStatus);
            var req = h.Requests.Last();
            Assert.Equal(HttpMethod.Post, req.Method);
            Assert.Equal(Factory.Hml + "/v1/signing-sessions", req.Uri.ToString());
            Assert.Equal(key, req.IdempotencyKey);
            var body = JsonNode.Parse(req.Body)!;
            Assert.Equal("DOCUMENT_SIGNATURE", body["purpose"]!.GetValue<string>());
            Assert.Equal("CLICK_ONLY", body["policy"]!["profile"]!.GetValue<string>());
            Assert.Equal("52998224725", body["signer"]!["cpf"]!.GetValue<string>()); // punctuation stripped
            Assert.Equal("u-1", body["signer"]!["userExternalId"]!.GetValue<string>());
            Assert.Equal(Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.4 fake")), body["document"]!["content"]!.GetValue<string>());
            Assert.Null(body["owner"]); // no owner -> no invite e-mail
            Assert.Null(body["expiresInMinutes"]);
            Assert.Null(body["deliverVia"]);

            Assert.Equal("ss_1", s.SessionId);
            Assert.Equal("tx_1", s.TransactionId);
            Assert.Equal("ss_secret_a+b/c=", s.ClientSecret);
            Assert.Equal("https://sign.signdocs.com.br/s/ss_1?cs=ss_secret_a%2Bb%2Fc%3D", s.SignerLink);
            Assert.Equal(new DateTime(2026, 12, 5, 13, 0, 0, DateTimeKind.Utc), s.ExpiresAt);
        }

        [Fact]
        public void CreateSigningSession_generates_a_uuid_idempotency_key_when_empty_and_reuses_it_on_retry()
        {
            var apiCalls = 0;
            var (lib, h, delays) = Factory.Create((r, n) =>
            {
                if (r.Uri.AbsolutePath == "/oauth2/token") return FakeHandler.Token();
                apiCalls++;
                return apiCalls == 1
                    ? FakeHandler.Json(HttpStatusCode.ServiceUnavailable, "{\"type\":\"x\",\"title\":\"Service Unavailable\",\"status\":503}")
                    : FakeHandler.Json(HttpStatusCode.Created, SessionJson);
            });

            var o = lib.CreateSigningSession(Cid, Csec, "hml", SessionRequest(), "", out _);

            Assert.True(o.Success);
            var creates = h.Requests.Where(r => r.Uri.AbsolutePath == "/v1/signing-sessions").ToList();
            Assert.Equal(2, creates.Count);
            Assert.True(Guid.TryParse(creates[0].IdempotencyKey, out _));
            Assert.Equal(creates[0].IdempotencyKey, creates[1].IdempotencyKey);
            Assert.Single(delays);
        }

        [Fact]
        public void Owner_is_sent_only_when_owner_email_is_set()
        {
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.Created, SessionJson.Replace("}", ",\"inviteSent\":true}")));

            var o = lib.CreateSigningSession(Cid, Csec, "hml", SessionRequest("dono@empresa.com.br"), "", out var s);

            Assert.True(o.Success);
            var body = JsonNode.Parse(h.Requests.Last().Body)!;
            Assert.Equal("dono@empresa.com.br", body["owner"]!["email"]!.GetValue<string>());
            Assert.Equal("Dono", body["owner"]!["name"]!.GetValue<string>());
            Assert.True(s.InviteSent);
        }

        [Fact]
        public void CreateSigningSession_validates_signer_locally()
        {
            var (lib, h, _) = Factory.Create((r, n) => FakeHandler.Token());
            var req = SessionRequest();
            req.Signer.Cpf = "";
            var o = lib.CreateSigningSession(Cid, Csec, "hml", req, "", out _);
            Assert.Equal("INVALID_INPUT", o.ErrorCode);
            Assert.Contains("Cpf or Signer.Cnpj", o.ErrorDetail);

            req = SessionRequest();
            req.ExpiresInMinutes = 2000;
            Assert.Equal("INVALID_INPUT", lib.CreateSigningSession(Cid, Csec, "hml", req, "", out _).ErrorCode);
            Assert.Empty(h.Requests);
        }

        // ── Error mapping and retries ──────────────────────────────────────

        [Fact]
        public void Problem_details_map_to_outcome_with_api_code()
        {
            var (lib, _, _) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.Conflict,
                    "{\"type\":\"https://api.signdocs.com.br/errors/conflict\",\"title\":\"Conflict\",\"status\":409,\"detail\":\"Session cannot be cancelled in status: COMPLETED\",\"code\":\"SESSION_NOT_ACTIVE\"}"));

            var o = lib.CancelSigningSession(Cid, Csec, "hml", "ss_1", out var res);

            Assert.False(o.Success);
            Assert.Equal(409, o.HttpStatus);
            Assert.Equal("SESSION_NOT_ACTIVE", o.ErrorCode);
            Assert.Equal("Conflict", o.ErrorTitle);
            Assert.Equal("Session cannot be cancelled in status: COMPLETED", o.ErrorDetail);
            Assert.False(o.Retryable);
            Assert.Equal(string.Empty, res.SessionId);
        }

        [Theory]
        [InlineData(400, "BAD_REQUEST")]
        [InlineData(403, "FORBIDDEN")]
        [InlineData(404, "NOT_FOUND")]
        [InlineData(422, "UNPROCESSABLE_ENTITY")]
        [InlineData(500, "SERVER_ERROR")]
        public void Status_without_api_code_maps_to_generic_code(int status, string code)
        {
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json((HttpStatusCode)status, "{\"type\":\"x\",\"title\":\"T\",\"status\":" + status + ",\"detail\":\"D\"}"));

            var o = lib.GetEnvelope(Cid, Csec, "hml", "env_1", out var env);

            Assert.Equal(code, o.ErrorCode);
            Assert.Equal(status, o.HttpStatus);
            Assert.Equal("D", o.ErrorDetail);
            Assert.NotNull(env.Sessions);
            Assert.Equal(1, h.Requests.Count(r => r.Uri.AbsolutePath.StartsWith("/v1/"))); // 500 is not retried
        }

        [Fact]
        public void Rate_limit_honours_Retry_After_then_succeeds()
        {
            var apiCalls = 0;
            var (lib, _, delays) = Factory.Create((r, n) =>
            {
                if (r.Uri.AbsolutePath == "/oauth2/token") return FakeHandler.Token();
                apiCalls++;
                return apiCalls == 1
                    ? FakeHandler.Json((HttpStatusCode)429, "{\"type\":\"x\",\"title\":\"Too Many Requests\",\"status\":429}", m => m.Headers.TryAddWithoutValidation("Retry-After", "7"))
                    : FakeHandler.Json(HttpStatusCode.OK, "{\"sessionId\":\"ss_1\",\"transactionId\":\"tx_1\",\"status\":\"COMPLETED\",\"completedAt\":\"2026-12-05T12:30:00Z\",\"evidenceId\":\"ev_1\"}");
            });

            var o = lib.GetSigningSessionStatus(Cid, Csec, "hml", "ss_1", out var s);

            Assert.True(o.Success);
            Assert.Equal(TimeSpan.FromSeconds(7), Assert.Single(delays));
            Assert.Equal("ev_1", s.EvidenceId);
            Assert.Equal(new DateTime(2026, 12, 5, 12, 30, 0, DateTimeKind.Utc), s.CompletedAt);
        }

        [Fact]
        public void Retry_After_beyond_the_time_budget_returns_RATE_LIMITED_immediately()
        {
            var (lib, h, delays) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json((HttpStatusCode)429, "{\"type\":\"x\",\"title\":\"Too Many Requests\",\"status\":429,\"detail\":\"Quota\"}", m => m.Headers.TryAddWithoutValidation("Retry-After", "600")));

            var o = lib.GetSigningSessionStatus(Cid, Csec, "hml", "ss_1", out _);

            Assert.False(o.Success);
            Assert.Equal("RATE_LIMITED", o.ErrorCode);
            Assert.Equal(600, o.RetryAfterSeconds);
            Assert.True(o.Retryable);
            Assert.Empty(delays);
            Assert.Equal(1, h.Requests.Count(r => r.Uri.AbsolutePath.StartsWith("/v1/")));
        }

        [Theory]
        [InlineData(502)]
        [InlineData(503)]
        [InlineData(504)]
        public void Gateway_errors_are_retried_up_to_three_attempts(int status)
        {
            var (lib, h, delays) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json((HttpStatusCode)status, "{\"type\":\"x\",\"title\":\"T\",\"status\":" + status + "}"));

            var o = lib.CancelEnvelope(Cid, Csec, "hml", "env_1", out _);

            Assert.False(o.Success);
            Assert.Equal(status, o.HttpStatus);
            Assert.True(o.Retryable);
            Assert.Equal(3, h.Requests.Count(r => r.Uri.AbsolutePath.StartsWith("/v1/")));
            Assert.Equal(2, delays.Count);
        }

        [Fact]
        public void Network_failure_becomes_NETWORK_ERROR_outcome()
        {
            var (lib, _, _) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : throw new HttpRequestException("connection reset"));

            var o = lib.GetEnvelope(Cid, Csec, "hml", "env_1", out _);

            Assert.False(o.Success);
            Assert.Equal(0, o.HttpStatus);
            Assert.Equal("NETWORK_ERROR", o.ErrorCode);
            Assert.True(o.Retryable);
        }

        // ── Envelopes ──────────────────────────────────────────────────────

        [Fact]
        public void Envelope_flow_maps_requests_and_responses()
        {
            var (lib, h, _) = Factory.Create((r, n) =>
            {
                switch (r.Uri.AbsolutePath)
                {
                    case "/oauth2/token": return FakeHandler.Token();
                    case "/v1/envelopes":
                        return FakeHandler.Json(HttpStatusCode.Created, "{\"envelopeId\":\"env_1\",\"status\":\"CREATED\",\"signingMode\":\"SEQUENTIAL\",\"totalSigners\":2,\"documentHash\":\"sha256:ab\",\"signerConfidentiality\":false,\"createdAt\":\"2026-12-05T12:00:00Z\",\"expiresAt\":\"2026-12-08T12:00:00Z\"}");
                    case "/v1/envelopes/env_1/sessions":
                        return FakeHandler.Json(HttpStatusCode.Created, "{\"sessionId\":\"ss_2\",\"transactionId\":\"tx_2\",\"signerIndex\":2,\"status\":\"ACTIVE\",\"url\":\"https://sign.signdocs.com.br/s/ss_2\",\"clientSecret\":\"ss_secret_x\",\"expiresAt\":\"2026-12-08T12:00:00Z\"}");
                    case "/v1/envelopes/env_1":
                        return FakeHandler.Json(HttpStatusCode.OK, "{\"envelopeId\":\"env_1\",\"status\":\"ACTIVE\",\"signingMode\":\"SEQUENTIAL\",\"totalSigners\":2,\"addedSessions\":2,\"completedSessions\":1,\"documentHash\":\"sha256:ab\",\"signerConfidentiality\":false,\"createdAt\":\"2026-12-05T12:00:00Z\",\"updatedAt\":\"2026-12-05T12:10:00Z\",\"expiresAt\":\"2026-12-08T12:00:00Z\",\"sessions\":[{\"sessionId\":\"ss_1\",\"transactionId\":\"tx_1\",\"signerIndex\":1,\"signerName\":\"A\",\"status\":\"COMPLETED\",\"completedAt\":\"2026-12-05T12:05:00Z\",\"evidenceId\":\"ev_1\"},{\"sessionId\":\"ss_2\",\"transactionId\":\"tx_2\",\"signerIndex\":2,\"signerName\":\"B\",\"status\":\"ACTIVE\"}]}");
                    case "/v1/envelopes/env_1/cancel":
                        return FakeHandler.Json(HttpStatusCode.OK, "{\"envelopeId\":\"env_1\",\"status\":\"CANCELLED\",\"cancelledCount\":1,\"preservedSignedCount\":1,\"cancelledSessions\":[]}");
                    default: return FakeHandler.Json(HttpStatusCode.NotFound, "{}");
                }
            });

            var o1 = lib.CreateEnvelope(Cid, Csec, "hml", new EnvelopeRequest
            {
                SigningMode = "sequential", TotalSigners = 2, DocumentContent = new byte[] { 1, 2, 3 }, DocumentFilename = "c.pdf",
                OwnerEmail = "dono@empresa.com.br", OwnerName = "Dono", ExpiresInMinutes = 10080,
            }, "", out var env);
            Assert.True(o1.Success);
            Assert.Equal("env_1", env.EnvelopeId);
            var createBody = JsonNode.Parse(h.Requests.Single(r => r.Uri.AbsolutePath == "/v1/envelopes").Body)!;
            Assert.Equal("SEQUENTIAL", createBody["signingMode"]!.GetValue<string>());
            Assert.Equal(10080, createBody["expiresInMinutes"]!.GetValue<int>());
            Assert.Equal("AQID", createBody["document"]!["content"]!.GetValue<string>());

            var o2 = lib.AddEnvelopeSigner(Cid, Csec, "hml", "env_1", new EnvelopeSignerRequest
            {
                SignerIndex = 2, PolicyProfile = "CLICK_ONLY",
                Signer = new Signer { Name = "B", UserExternalId = "u-2", Cnpj = "11.222.333/0001-81" },
                DeliverVia = new List<string> { "EMAIL", " " },
            }, "key-signer-2", out var sess);
            Assert.True(o2.Success);
            var addReq = h.Requests.Single(r => r.Uri.AbsolutePath == "/v1/envelopes/env_1/sessions");
            Assert.Equal("key-signer-2", addReq.IdempotencyKey);
            var addBody = JsonNode.Parse(addReq.Body)!;
            Assert.Equal(2, addBody["signerIndex"]!.GetValue<int>());
            Assert.Equal("11222333000181", addBody["signer"]!["cnpj"]!.GetValue<string>());
            Assert.Equal("email", Assert.Single(addBody["deliverVia"]!.AsArray())!.GetValue<string>());
            Assert.Equal("https://sign.signdocs.com.br/s/ss_2?cs=ss_secret_x", sess.SignerLink);

            var o3 = lib.GetEnvelope(Cid, Csec, "hml", "env_1", out var det);
            Assert.True(o3.Success);
            Assert.Equal(2, det.Sessions.Count);
            Assert.Equal("ev_1", det.Sessions[0].EvidenceId);
            Assert.Equal(new DateTime(1900, 1, 1), det.Sessions[1].CompletedAt);

            var o4 = lib.CancelEnvelope(Cid, Csec, "hml", "env_1", out var canc);
            Assert.True(o4.Success);
            Assert.Equal(1, canc.PreservedSignedCount);
        }

        [Fact]
        public void Envelope_validation_happens_before_any_call()
        {
            var (lib, h, _) = Factory.Create((r, n) => FakeHandler.Token());
            Assert.Equal("INVALID_INPUT", lib.CreateEnvelope(Cid, Csec, "hml", new EnvelopeRequest { SigningMode = "ALL", TotalSigners = 2, DocumentContent = new byte[] { 1 } }, "", out _).ErrorCode);
            Assert.Equal("INVALID_INPUT", lib.CreateEnvelope(Cid, Csec, "hml", new EnvelopeRequest { SigningMode = "PARALLEL", TotalSigners = 1, DocumentContent = new byte[] { 1 } }, "", out _).ErrorCode);
            Assert.Equal("INVALID_INPUT", lib.CreateEnvelope(Cid, Csec, "hml", new EnvelopeRequest { SigningMode = "PARALLEL", TotalSigners = 2, DocumentContent = new byte[] { 1 }, ExpiresInMinutes = 10081 }, "", out _).ErrorCode);
            Assert.Equal("INVALID_INPUT", lib.AddEnvelopeSigner(Cid, Csec, "hml", "env_1", new EnvelopeSignerRequest { SignerIndex = 0, PolicyProfile = "CLICK_ONLY", Signer = new Signer { Name = "A", UserExternalId = "u", Cpf = "52998224725" } }, "", out _).ErrorCode);
            Assert.Empty(h.Requests);
        }

        // ── Binary downloads ───────────────────────────────────────────────

        [Fact]
        public void DownloadSignedDocument_fetches_presigned_url_without_authorization()
        {
            var pdf = Encoding.ASCII.GetBytes("%PDF-1.7 signed");
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.Host switch
            {
                "s3.test" => FakeHandler.Bytes(pdf, "application/pdf"),
                _ when r.Uri.AbsolutePath == "/oauth2/token" => FakeHandler.Token(),
                _ => FakeHandler.Json(HttpStatusCode.OK, "{\"transactionId\":\"tx_1\",\"documentFormat\":\"pdf\",\"expiresIn\":3600,\"signedUrl\":\"https://s3.test/bucket/tx_1-signed.pdf?X-Amz-Signature=abc\",\"originalUrl\":\"https://s3.test/bucket/tx_1.pdf?X-Amz-Signature=def\"}"),
            });

            var o = lib.DownloadSignedDocument(Cid, Csec, "hml", "tx_1", "", out var doc);

            Assert.True(o.Success);
            Assert.Equal(pdf, doc.Content);
            Assert.Equal("application/pdf", doc.ContentType);
            Assert.Equal(pdf.Length, doc.SizeBytes);
            Assert.Equal("tx_1-assinado.pdf", doc.FileName);
            var apiReq = h.Requests.Single(r => r.Uri.AbsolutePath == "/v1/transactions/tx_1/download");
            Assert.StartsWith("Bearer ", apiReq.Authorization);
            var s3Req = h.Requests.Single(r => r.Uri.Host == "s3.test");
            Assert.Null(s3Req.Authorization);
            Assert.Contains("X-Amz-Signature=abc", s3Req.Uri.Query);
        }

        [Fact]
        public void DownloadSignedDocument_with_presigned_url_needs_no_credentials()
        {
            var (lib, h, _) = Factory.Create((r, n) => FakeHandler.Bytes(new byte[] { 9, 9 }, "application/pdf"));
            var o = lib.DownloadSignedDocument("", "", "", "", "https://s3.test/b/doc%20final.pdf?sig=1", out var doc);
            Assert.True(o.Success);
            Assert.Equal("doc final.pdf", doc.FileName);
            Assert.Null(Assert.Single(h.Requests).Authorization);
        }

        [Fact]
        public void DownloadSignedDocument_rejects_ambiguous_or_non_https_input()
        {
            var (lib, h, _) = Factory.Create((r, n) => FakeHandler.Token());
            Assert.Equal("INVALID_INPUT", lib.DownloadSignedDocument(Cid, Csec, "hml", "tx_1", "https://s3.test/x", out _).ErrorCode);
            Assert.Equal("INVALID_INPUT", lib.DownloadSignedDocument(Cid, Csec, "hml", "", "", out _).ErrorCode);
            Assert.Equal("INVALID_INPUT", lib.DownloadSignedDocument("", "", "", "", "http://s3.test/x", out _).ErrorCode);
            Assert.Empty(h.Requests);
        }

        [Fact]
        public void Expired_presigned_url_is_reported_clearly()
        {
            var (lib, _, _) = Factory.Create((r, n) => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("<Error>AccessDenied</Error>") });
            var o = lib.DownloadSignedDocument("", "", "", "", "https://s3.test/x.pdf", out _);
            Assert.False(o.Success);
            Assert.Equal(403, o.HttpStatus);
            Assert.Equal("FORBIDDEN", o.ErrorCode);
            Assert.Contains("expires", o.ErrorDetail);
        }

        [Fact]
        public void Downloads_above_the_ODC_payload_limit_fail_with_url_kept()
        {
            var big = new byte[5_600_000];
            var (lib, _, _) = Factory.Create((r, n) => r.Uri.Host == "s3.test"
                ? FakeHandler.Bytes(big, "application/pdf")
                : r.Uri.AbsolutePath == "/oauth2/token" ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.OK, "{\"envelopeId\":\"env_1\",\"downloadUrl\":\"https://s3.test/env_1.pdf?s=1\",\"expiresIn\":3600,\"signerCount\":3}"));

            var o = lib.GetCombinedDocument(Cid, Csec, "hml", "env_1", out var doc);

            Assert.False(o.Success);
            Assert.Equal("PAYLOAD_TOO_LARGE", o.ErrorCode);
            Assert.Equal("https://s3.test/env_1.pdf?s=1", doc.DownloadUrl);
            Assert.Empty(doc.Content);
        }

        [Fact]
        public void GetCombinedDocument_returns_binary_and_signer_count()
        {
            var pdf = new byte[] { 0x25, 0x50, 0x44, 0x46 };
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.Host == "s3.test"
                ? FakeHandler.Bytes(pdf, "application/pdf")
                : r.Uri.AbsolutePath == "/oauth2/token" ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.OK, "{\"envelopeId\":\"env_1\",\"downloadUrl\":\"https://s3.test/env_1.pdf?s=1\",\"expiresIn\":3600,\"signerCount\":3}"));

            var o = lib.GetCombinedDocument(Cid, Csec, "hml", "env_1", out var doc);

            Assert.True(o.Success);
            Assert.Equal(pdf, doc.Content);
            Assert.Equal(3, doc.SignerCount);
            Assert.Equal("envelope-env_1-assinado.pdf", doc.FileName);
            Assert.Equal(HttpMethod.Post, h.Requests.Single(r => r.Uri.AbsolutePath == "/v1/envelopes/env_1/combined-stamp").Method);
            Assert.Null(h.Requests.Single(r => r.Uri.Host == "s3.test").Authorization);
        }

        // ── Resend ─────────────────────────────────────────────────────────

        [Fact]
        public void ResendSigningInvite_sends_body_only_with_channels_and_always_a_key()
        {
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.OK, "{\"sessionId\":\"ss_1\",\"transactionId\":\"tx_1\",\"resentAt\":\"2026-12-05T12:00:00Z\",\"to\":\"maria@example.com\"}"));

            Assert.True(lib.ResendSigningInvite(Cid, Csec, "hml", "ss_1", new List<string>(), "", out var r1).Success);
            Assert.True(lib.ResendSigningInvite(Cid, Csec, "hml", "ss_1", new List<string> { "whatsapp" }, "k2", out _).Success);

            var calls = h.Requests.Where(r => r.Uri.AbsolutePath == "/v1/signing-sessions/ss_1/resend-invite").ToList();
            Assert.Equal(string.Empty, calls[0].Body);
            Assert.True(Guid.TryParse(calls[0].IdempotencyKey, out _));
            Assert.Equal("{\"deliverVia\":[\"whatsapp\"]}", calls[1].Body);
            Assert.Equal("k2", calls[1].IdempotencyKey);
            Assert.Equal("maria@example.com", r1.To);
        }

        [Fact]
        public void Every_request_carries_an_explicit_User_Agent()
        {
            // The CloudFront WAF in front of the API rejects requests without a User-Agent
            // (and .NET HttpClient sends none by default): token, API and pre-signed downloads.
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.Host == "s3.test"
                ? FakeHandler.Bytes(new byte[] { 1 }, "application/pdf")
                : r.Uri.AbsolutePath == "/oauth2/token" ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.OK, "{\"transactionId\":\"tx_1\",\"expiresIn\":3600,\"signedUrl\":\"https://s3.test/x.pdf?s=1\"}"));

            Assert.True(lib.DownloadSignedDocument(Cid, Csec, "hml", "tx_1", "", out _).Success);

            Assert.Equal(3, h.Requests.Count);
            Assert.All(h.Requests, r => Assert.Equal("signdocs-brasil-outsystems/0.1.0", r.UserAgent));
        }

        [Fact]
        public void Ids_are_escaped_in_the_path()
        {
            var (lib, h, _) = Factory.Create((r, n) => r.Uri.AbsolutePath == "/oauth2/token"
                ? FakeHandler.Token()
                : FakeHandler.Json(HttpStatusCode.NotFound, "{\"type\":\"x\",\"title\":\"Not Found\",\"status\":404}"));
            lib.GetSigningSessionStatus(Cid, Csec, "hml", "../oauth2/token?x=1", out _);
            Assert.Contains(h.Requests, r => r.Uri.AbsoluteUri == Factory.Hml + "/v1/signing-sessions/..%2Foauth2%2Ftoken%3Fx%3D1/status");
        }
    }
}
