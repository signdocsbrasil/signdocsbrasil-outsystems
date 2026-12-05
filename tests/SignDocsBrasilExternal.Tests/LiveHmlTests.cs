using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SignDocsBrasil.OutSystems.Internal;
using SignDocsBrasil.OutSystems.Structures;
using Xunit;
using Xunit.Abstractions;

namespace SignDocsBrasil.OutSystems.Tests
{
    /// <summary>
    /// Optional smoke test against HML (https://api-hml.signdocs.com.br). Runs only when
    /// SIGNDOCS_LIVE=1 and SIGNDOCS_CLIENT_ID / SIGNDOCS_CLIENT_SECRET are set; otherwise it
    /// returns immediately. Creates a session WITHOUT owner (so no invite e-mail is sent),
    /// reads its status and cancels it. Never prints credentials or the signer's clientSecret.
    ///   SIGNDOCS_LIVE=1 dotnet test --filter Category=live
    /// </summary>
    [Trait("Category", "live")]
    public class LiveHmlTests
    {
        private readonly ITestOutputHelper _out;
        public LiveHmlTests(ITestOutputHelper output) => _out = output;

        [Fact]
        public void Token_create_status_cancel_on_hml()
        {
            var id = Environment.GetEnvironmentVariable("SIGNDOCS_CLIENT_ID");
            var secret = Environment.GetEnvironmentVariable("SIGNDOCS_CLIENT_SECRET");
            if (Environment.GetEnvironmentVariable("SIGNDOCS_LIVE") != "1" || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(secret))
            {
                _out.WriteLine("Skipped: set SIGNDOCS_LIVE=1, SIGNDOCS_CLIENT_ID and SIGNDOCS_CLIENT_SECRET to run.");
                return;
            }

            ApiClient.ClearTokenCache();
            var lib = new SignDocsBrasil(NullLogger.Instance);

            var t = lib.GetAccessToken(id, secret, "hml", out var info);
            _out.WriteLine($"token: success={t.Success} status={t.HttpStatus} code={t.ErrorCode} scope='{info.Scope}' expiresAt={info.ExpiresAt:O}");
            Assert.True(t.Success, t.ErrorDetail);

            var pdf = Encoding.ASCII.GetBytes(MinimalPdf);
            var req = new SigningSessionRequest
            {
                PolicyProfile = "CLICK_ONLY",
                Signer = new Signer { Name = "Teste OutSystems", UserExternalId = "outsystems-smoke", Cpf = "52998224725", Email = "teste-outsystems@example.com" },
                DocumentContent = pdf,
                DocumentFilename = "teste-outsystems.pdf",
                ExpiresInMinutes = 10,
                // No OwnerEmail: no invite e-mail is sent.
            };
            var c = lib.CreateSigningSession(id, secret, "hml", req, Guid.NewGuid().ToString(), out var session);
            _out.WriteLine($"create: success={c.Success} status={c.HttpStatus} code={c.ErrorCode} detail='{c.ErrorDetail}' sessionId={session.SessionId} sessionStatus={session.Status} inviteSent={session.InviteSent} hasSecret={session.ClientSecret.Length > 0} linkHasCs={session.SignerLink.Contains("?cs=")}");
            Assert.True(c.Success, c.ErrorDetail);
            Assert.False(session.InviteSent);

            var s = lib.GetSigningSessionStatus(id, secret, "hml", session.SessionId, out var status);
            _out.WriteLine($"status: success={s.Success} status={s.HttpStatus} sessionStatus={status.Status}");
            Assert.True(s.Success, s.ErrorDetail);
            Assert.Equal("ACTIVE", status.Status);

            var x = lib.CancelSigningSession(id, secret, "hml", session.SessionId, out var cancelled);
            _out.WriteLine($"cancel: success={x.Success} status={x.HttpStatus} sessionStatus={cancelled.Status} cancelledAt={cancelled.CancelledAt:O}");
            Assert.True(x.Success, x.ErrorDetail);
            Assert.Equal("CANCELLED", cancelled.Status);
        }

        private const string MinimalPdf =
            "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n" +
            "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Contents 4 0 R/Resources<</Font<</F1 5 0 R>>>>>>endobj\n" +
            "4 0 obj<</Length 58>>stream\nBT /F1 18 Tf 72 720 Td (SignDocs Brasil - teste OutSystems) Tj ET\nendstream endobj\n" +
            "5 0 obj<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF\n";
    }
}
