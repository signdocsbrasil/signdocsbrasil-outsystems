using OutSystems.ExternalLibraries.SDK;
using SignDocsBrasil.OutSystems.Structures;

namespace SignDocsBrasil.OutSystems
{
    /// <summary>
    /// SignDocs Brasil e-signature API for OutSystems Developer Cloud (ODC).
    /// Every action receives the API credentials (ClientId, ClientSecret, Environment) as inputs,
    /// because external libraries are stateless (no settings, no state between calls).
    /// Wrap these actions in an ODC library that reads the credentials from (secret) Settings.
    /// </summary>
    [OSInterface(
        Name = "SignDocsBrasilExternal",
        Description = "SignDocs Brasil e-signature API (https://docs.signdocs.com.br): signing sessions, multi-signer envelopes, signed document download and webhook signature verification. Credentials are passed on every call; wrap it with the 'SignDocs Brasil' ODC library, which reads them from secret Settings.",
        IconResourceName = "SignDocsBrasil.OutSystems.resources.signdocs.png")]
    public interface ISignDocsBrasil
    {
        [OSAction(Description = "Diagnostic: obtains (or reuses from the best-effort cache) an OAuth2 client_credentials token and returns its scope and expiry. The token itself is never returned. Use it to validate credentials.", ReturnName = "Outcome")]
        Outcome GetAccessToken(
            [OSParameter(Description = "API client Id (from the SignDocs Brasil app, Enterprise/API plan).")] string clientId,
            [OSParameter(Description = "API client secret. Keep it in a secret Setting; never hardcode or log it.")] string clientSecret,
            [OSParameter(Description = "hml (homologation/sandbox, https://api-hml.signdocs.com.br) or prod (https://api.signdocs.com.br).")] string environment,
            [OSParameter(Description = "Token diagnostic data.")] out AccessTokenInfo tokenInfo);

        [OSAction(Description = "Creates a single-signer signing session (Assinatura Expressa) with an inline document and returns the hosted signing link. The invite e-mail is sent ONLY when OwnerEmail is set and differs from the signer e-mail. The returned ClientSecret/SignerLink are the signer's credential: show them only to that signer.", ReturnName = "Outcome")]
        Outcome CreateSigningSession(
            [OSParameter(Description = "API client Id.")] string clientId,
            [OSParameter(Description = "API client secret.")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Session request.")] SigningSessionRequest request,
            [OSParameter(Description = "Optional X-Idempotency-Key (UUID). Repeating the same key and body within 24h returns the original response without consuming quota. Pass a key you persist (e.g. per business record) to make your own retries safe; empty = a random key per call.")] string idempotencyKey,
            [OSParameter(Description = "Created session. ClientSecret and SignerLink are the signer's credential.")] out SigningSession session);

        [OSAction(Description = "Gets the lightweight status of a signing session (ACTIVE, COMPLETED, CANCELLED, EXPIRED, FAILED). Prefer webhooks over polling.", ReturnName = "Outcome")]
        Outcome GetSigningSessionStatus(
            [OSParameter(Description = "API client Id.")] string clientId,
            [OSParameter(Description = "API client secret.")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Signing session Id (ss_...).")] string sessionId,
            [OSParameter(Description = "Session status.")] out SigningSessionStatus status);

        [OSAction(Description = "Cancels an ACTIVE signing session (cascades to the transaction).", ReturnName = "Outcome")]
        Outcome CancelSigningSession(
            [OSParameter(Description = "API client Id.")] string clientId,
            [OSParameter(Description = "API client secret.")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Signing session Id.")] string sessionId,
            [OSParameter(Description = "Cancellation result.")] out CancelledSigningSession result);

        [OSAction(Description = "Resends the invite of an ACTIVE session through the channels recorded at creation (or the given ones). Limited to one resend per 60 seconds per session (HTTP 409 otherwise). WhatsApp resends consume the tenant's message quota.", ReturnName = "Outcome")]
        Outcome ResendSigningInvite(
            [OSParameter(Description = "API client Id.")] string clientId,
            [OSParameter(Description = "API client secret.")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Signing session Id.")] string sessionId,
            [OSParameter(Description = "Optional channels for this resend: email and/or whatsapp. Empty = channels recorded at creation (or e-mail).")] List<string> deliverVia,
            [OSParameter(Description = "Optional X-Idempotency-Key. Use a NEW key for every resend you intend; empty = random key per call.")] string idempotencyKey,
            [OSParameter(Description = "Resend result.")] out ResentInvite result);

        [OSAction(Description = "Creates a multi-signer envelope over one document (PARALLEL or SEQUENTIAL). Then call AddEnvelopeSigner once per signer.", ReturnName = "Outcome")]
        Outcome CreateEnvelope(
            [OSParameter(Description = "API client Id.")] string clientId,
            [OSParameter(Description = "API client secret.")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Envelope request.")] EnvelopeRequest request,
            [OSParameter(Description = "Optional X-Idempotency-Key (UUID); empty = random key per call.")] string idempotencyKey,
            [OSParameter(Description = "Created envelope.")] out Envelope envelope);

        [OSAction(Description = "Adds a signer session to an envelope. In SEQUENTIAL envelopes SignDocs defers later invites until each signer's turn. The ClientSecret/SignerLink are returned only once and are that signer's credential.", ReturnName = "Outcome")]
        Outcome AddEnvelopeSigner(
            [OSParameter(Description = "API client Id.")] string clientId,
            [OSParameter(Description = "API client secret.")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Envelope Id (env_...).")] string envelopeId,
            [OSParameter(Description = "Signer request.")] EnvelopeSignerRequest request,
            [OSParameter(Description = "Optional X-Idempotency-Key. Use a DISTINCT key per signer; repeating it returns the original response (including the ClientSecret). Empty = random key per call.")] string idempotencyKey,
            [OSParameter(Description = "Created signer session.")] out EnvelopeSession session);

        [OSAction(Description = "Gets envelope details, including each signer session's status.", ReturnName = "Outcome")]
        Outcome GetEnvelope(
            [OSParameter(Description = "API client Id.")] string clientId,
            [OSParameter(Description = "API client secret.")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Envelope Id.")] string envelopeId,
            [OSParameter(Description = "Envelope details.")] out EnvelopeDetails envelope);

        [OSAction(Description = "Cancels an envelope and its pending sessions. Completed signatures are preserved. Idempotent.", ReturnName = "Outcome")]
        Outcome CancelEnvelope(
            [OSParameter(Description = "API client Id.")] string clientId,
            [OSParameter(Description = "API client secret.")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Envelope Id.")] string envelopeId,
            [OSParameter(Description = "Cancellation result.")] out CancelledEnvelope result);

        [OSAction(Description = "Generates (or retrieves) the combined signed PDF of a COMPLETED envelope and returns its content as Binary Data (HTTP 409 while signatures are pending).", ReturnName = "Outcome")]
        Outcome GetCombinedDocument(
            [OSParameter(Description = "API client Id.")] string clientId,
            [OSParameter(Description = "API client secret.")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Envelope Id.")] string envelopeId,
            [OSParameter(Description = "Combined signed document.")] out DocumentFile document);

        [OSAction(Description = "Downloads a signed document as Binary Data. Give TransactionId (the action asks the API for a fresh pre-signed URL: signed PDF, or .p7s for non-PDF documents) or a PresignedUrl you already have (e.g. from a webhook). Pre-signed URLs are fetched WITHOUT the Authorization header.", ReturnName = "Outcome")]
        Outcome DownloadSignedDocument(
            [OSParameter(Description = "API client Id (required with TransactionId).")] string clientId,
            [OSParameter(Description = "API client secret (required with TransactionId).")] string clientSecret,
            [OSParameter(Description = "hml or prod.")] string environment,
            [OSParameter(Description = "Transaction Id (tx_...). Leave empty when passing PresignedUrl.")] string transactionId,
            [OSParameter(Description = "HTTPS pre-signed URL to fetch directly. Leave empty when passing TransactionId.")] string presignedUrl,
            [OSParameter(Description = "Downloaded document.")] out DocumentFile document);

        [OSAction(Description = "Verifies a SignDocs Brasil webhook delivery: HMAC-SHA256 hex of \"{timestamp}.{rawBody}\" with the webhook secret, compared in constant time, and the timestamp must be within the tolerance (default 300 s). Pass the X-SignDocs-Signature and X-SignDocs-Timestamp headers and the RAW request body exactly as received.", ReturnName = "IsValid", ReturnType = OSDataType.Boolean)]
        bool VerifyWebhookSignature(
            [OSParameter(Description = "Webhook secret returned when the webhook was registered.")] string webhookSecret,
            [OSParameter(Description = "Value of the X-SignDocs-Signature header (hex).")] string signatureHeader,
            [OSParameter(Description = "Value of the X-SignDocs-Timestamp header (Unix seconds).")] string timestampHeader,
            [OSParameter(Description = "Raw request body text, byte-for-byte as received (do not re-serialize the JSON).")] string rawBody,
            [OSParameter(Description = "Maximum accepted age of the timestamp in seconds. Default 300.")] int toleranceSeconds = 300);
    }
}
