using Xunit;

namespace SignDocsBrasil.OutSystems.Tests
{
    /// <summary>
    /// Vectors computed with the official Python SDK algorithm
    /// (sdks/python/signdocs_brasil/webhook_verifier.py): hmac.new(secret, f"{int(ts)}.{body}", sha256).hexdigest().
    /// </summary>
    public class WebhookTests
    {
        public static IEnumerable<object[]> Vectors => new[]
        {
            new object[] { "whsec_test_123", "1765000000",
                "{\"id\":\"evt_1\",\"eventType\":\"SIGNING_SESSION.COMPLETED\",\"tenantId\":\"t_x\",\"transactionId\":\"tx_1\",\"timestamp\":\"2026-12-05T12:00:00.000Z\",\"data\":{\"sessionId\":\"ss_1\"}}",
                "52cf23842c8ab379b09c907d6d1a577daca99dee5aada3b3453b354a7f73a706" },
            new object[] { "segredo-ç-ñ", "1765000123",
                "{\"nome\":\"João da Silva\",\"valor\":\"R$ 5.000,00\"}",
                "144ff4ea9ee588b4ecc5f028d14c1f70124616fef3ce92aa24f32f9f4d6f7edc" },
            new object[] { "s", "1765000000", "",
                "f1e71528dea607b5bc507c12f982126f1a059079c739b8aec95fbff2c166cb32" },
        };

        private static SignDocsBrasil Lib(long now) => Factory.Create((r, n) => throw new InvalidOperationException("no HTTP expected"), now).lib;

        [Theory]
        [MemberData(nameof(Vectors))]
        public void Accepts_python_vectors(string secret, string ts, string body, string sig)
        {
            Assert.True(Lib(long.Parse(ts)).VerifyWebhookSignature(secret, sig, ts, body));
        }

        [Theory]
        [MemberData(nameof(Vectors))]
        public void Accepts_timestamp_with_surrounding_whitespace_like_python_int(string secret, string ts, string body, string sig)
        {
            Assert.True(Lib(long.Parse(ts)).VerifyWebhookSignature(secret, sig, " " + ts + " ", body));
        }

        [Theory]
        [MemberData(nameof(Vectors))]
        public void Rejects_uppercase_hex_like_python_compare_digest(string secret, string ts, string body, string sig)
        {
            Assert.False(Lib(long.Parse(ts)).VerifyWebhookSignature(secret, sig.ToUpperInvariant(), ts, body));
        }

        [Theory]
        [MemberData(nameof(Vectors))]
        public void Rejects_tampered_body_wrong_secret_and_wrong_signature(string secret, string ts, string body, string sig)
        {
            var lib = Lib(long.Parse(ts));
            Assert.False(lib.VerifyWebhookSignature(secret, sig, ts, body + " "));
            Assert.False(lib.VerifyWebhookSignature(secret + "x", sig, ts, body));
            Assert.False(lib.VerifyWebhookSignature(secret, sig.Substring(0, 63) + (sig[63] == '0' ? "1" : "0"), ts, body));
            Assert.False(lib.VerifyWebhookSignature(secret, sig, (long.Parse(ts) + 1).ToString(), body));
        }

        [Fact]
        public void Tolerance_boundary_is_inclusive_at_300_seconds()
        {
            const string secret = "whsec_test_123";
            const string ts = "1765000000";
            var body = (string)Vectors.First()[2];
            const string sig = "52cf23842c8ab379b09c907d6d1a577daca99dee5aada3b3453b354a7f73a706";

            Assert.True(Lib(1765000300).VerifyWebhookSignature(secret, sig, ts, body));
            Assert.True(Lib(1764999700).VerifyWebhookSignature(secret, sig, ts, body));
            Assert.False(Lib(1765000301).VerifyWebhookSignature(secret, sig, ts, body));
            Assert.False(Lib(1764999699).VerifyWebhookSignature(secret, sig, ts, body));
            // Custom tolerance; 0 or negative falls back to the default 300.
            Assert.True(Lib(1765000600).VerifyWebhookSignature(secret, sig, ts, body, 600));
            Assert.False(Lib(1765000301).VerifyWebhookSignature(secret, sig, ts, body, 0));
        }

        [Fact]
        public void Rejects_garbage_input_without_throwing()
        {
            var lib = Lib(1765000000);
            Assert.False(lib.VerifyWebhookSignature("s", "abc", "not-a-number", "{}"));
            Assert.False(lib.VerifyWebhookSignature("s", "", "1765000000", "{}"));
            Assert.False(lib.VerifyWebhookSignature("", "abc", "1765000000", "{}"));
            Assert.False(lib.VerifyWebhookSignature("s", "abc", "", "{}"));
            Assert.False(lib.VerifyWebhookSignature("s", "abc", "1765000000", null!));
        }
    }
}
