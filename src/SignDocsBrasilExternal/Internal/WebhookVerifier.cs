using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SignDocsBrasil.OutSystems.Internal
{
    /// <summary>
    /// Port of the official Python SDK verifier (signdocs_brasil/webhook_verifier.py):
    /// signing input "{timestamp}.{body}", HMAC-SHA256 hex digest, constant-time comparison
    /// against the header value, and a timestamp tolerance (default 300 s).
    /// </summary>
    internal static class WebhookVerifier
    {
        internal const int DefaultToleranceSeconds = 300;

        internal static bool Verify(string body, string signatureHeader, string timestampHeader, string secret, int toleranceSeconds, long nowUnixSeconds)
        {
            if (signatureHeader is null || secret is null) return false;
            body ??= string.Empty;

            // Python: int(timestamp_header) -> accepts surrounding whitespace and a sign.
            if (!long.TryParse(timestampHeader, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out var timestamp))
            {
                return false;
            }

            if (Math.Abs(nowUnixSeconds - timestamp) > toleranceSeconds) return false;

            // Python formats the parsed int, so the signing input uses the canonical number.
            var signingInput = timestamp.ToString(CultureInfo.InvariantCulture) + "." + body;
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            var expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(signingInput))).ToLowerInvariant();

            // Python: hmac.compare_digest(signature_header, expected) -> exact, case-sensitive.
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(signatureHeader), Encoding.UTF8.GetBytes(expected));
        }
    }
}
