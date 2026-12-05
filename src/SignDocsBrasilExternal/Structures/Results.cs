using OutSystems.ExternalLibraries.SDK;

namespace SignDocsBrasil.OutSystems.Structures
{
    [OSStructure(Description = "Diagnostic information about the OAuth2 access token. The token itself is never returned.")]
    public struct AccessTokenInfo
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "Token type (Bearer).")]
        public string TokenType;

        [OSStructureField(DataType = OSDataType.Text, Length = 500, Description = "Granted scopes, space separated.")]
        public string Scope;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC expiry of the token.")]
        public DateTime ExpiresAt;

        [OSStructureField(DataType = OSDataType.Boolean, Description = "True when the token came from the best-effort in-memory cache instead of a new /oauth2/token call.")]
        public bool FromCache;
    }

    [OSStructure(Description = "Result of CreateSigningSession. Url, ClientSecret and SignerLink are the SIGNER'S CREDENTIAL: show them only to that signer.")]
    public struct SigningSession
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Signing session Id (ss_...).")]
        public string SessionId;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Underlying transaction Id (tx_...). Use it with DownloadSignedDocument.")]
        public string TransactionId;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "ACTIVE, COMPLETED, CANCELLED, EXPIRED or FAILED.")]
        public string Status;

        [OSStructureField(DataType = OSDataType.Text, Length = 2000, Description = "Hosted signing page address. Does NOT open on its own: the link is Url?cs=ClientSecret (see SignerLink).")]
        public string Url;

        [OSStructureField(DataType = OSDataType.Text, Length = 4000, Description = "WARNING - signer credential (ss_secret_...). Anyone holding it can act as the signer in this session. Never log it, store it in plain text, or show it to anyone other than this signer.")]
        public string ClientSecret;

        [OSStructureField(DataType = OSDataType.Text, Length = 6000, Description = "WARNING - signer credential. Ready-to-use signing link (Url?cs=<url-encoded ClientSecret>). Open/redirect it only for the signer (e.g. your own logged-in end user).")]
        public string SignerLink;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC expiry of the session.")]
        public DateTime ExpiresAt;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC creation time.")]
        public DateTime CreatedAt;

        [OSStructureField(DataType = OSDataType.Boolean, Description = "True when SignDocs e-mailed the invite (only with Owner set and owner e-mail different from signer e-mail).")]
        public bool InviteSent;

        [OSStructureField(DataType = OSDataType.Boolean, Description = "True when Meta ACCEPTED the WhatsApp invite (acceptance is not delivery).")]
        public bool WhatsappInviteSent;
    }

    [OSStructure(Description = "Lightweight signing session status (for polling).")]
    public struct SigningSessionStatus
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Signing session Id.")]
        public string SessionId;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Transaction Id.")]
        public string TransactionId;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "ACTIVE, COMPLETED, CANCELLED, EXPIRED or FAILED.")]
        public string Status;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC completion time (NullDate when not completed).")]
        public DateTime CompletedAt;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Evidence Id (when COMPLETED).")]
        public string EvidenceId;
    }

    [OSStructure(Description = "Result of CancelSigningSession.")]
    public struct CancelledSigningSession
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Signing session Id.")]
        public string SessionId;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Transaction Id.")]
        public string TransactionId;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "New status (CANCELLED).")]
        public string Status;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC cancellation time.")]
        public DateTime CancelledAt;
    }

    [OSStructure(Description = "Result of ResendSigningInvite.")]
    public struct ResentInvite
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Signing session Id.")]
        public string SessionId;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Transaction Id.")]
        public string TransactionId;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC resend time.")]
        public DateTime ResentAt;

        [OSStructureField(DataType = OSDataType.Text, Length = 250, Description = "E-mail the invite was resent to (only when e-mail was used).")]
        public string To;

        [OSStructureField(DataType = OSDataType.Boolean, Description = "True when Meta accepted the WhatsApp message (not proof of delivery).")]
        public bool WhatsappInviteSent;
    }

    [OSStructure(Description = "Result of CreateEnvelope.")]
    public struct Envelope
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Envelope Id (env_...).")]
        public string EnvelopeId;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "CREATED, ACTIVE, COMPLETED, CANCELLED or EXPIRED.")]
        public string Status;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "PARALLEL or SEQUENTIAL.")]
        public string SigningMode;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Expected number of signers.")]
        public int TotalSigners;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "SHA-256 of the document (sha256:...).")]
        public string DocumentHash;

        [OSStructureField(DataType = OSDataType.Boolean, Description = "Effective signer confidentiality (tenant default).")]
        public bool SignerConfidentiality;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC creation time.")]
        public DateTime CreatedAt;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC deadline.")]
        public DateTime ExpiresAt;
    }

    [OSStructure(Description = "Result of AddEnvelopeSigner. Url, ClientSecret and SignerLink are THAT SIGNER'S CREDENTIAL and cannot be retrieved again.")]
    public struct EnvelopeSession
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Signing session Id.")]
        public string SessionId;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Transaction Id.")]
        public string TransactionId;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Signer position.")]
        public int SignerIndex;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "Session status.")]
        public string Status;

        [OSStructureField(DataType = OSDataType.Text, Length = 2000, Description = "Hosted signing page address (needs ?cs=ClientSecret).")]
        public string Url;

        [OSStructureField(DataType = OSDataType.Text, Length = 4000, Description = "WARNING - signer credential. Show only to this signer; never log it.")]
        public string ClientSecret;

        [OSStructureField(DataType = OSDataType.Text, Length = 6000, Description = "WARNING - signer credential. Ready-to-use link Url?cs=<ClientSecret>. In SEQUENTIAL envelopes it only works when it is this signer's turn.")]
        public string SignerLink;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC expiry.")]
        public DateTime ExpiresAt;

        [OSStructureField(DataType = OSDataType.Boolean, Description = "True when SignDocs e-mailed the invite now (SEQUENTIAL: later signers are invited server-side when their turn comes).")]
        public bool InviteSent;

        [OSStructureField(DataType = OSDataType.Boolean, Description = "True when Meta accepted the WhatsApp invite.")]
        public bool WhatsappInviteSent;
    }

    [OSStructure(Description = "Summary of one signer session inside an envelope.")]
    public struct EnvelopeSessionSummary
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Signing session Id.")]
        public string SessionId;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Transaction Id.")]
        public string TransactionId;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Signer position.")]
        public int SignerIndex;

        [OSStructureField(DataType = OSDataType.Text, Length = 250, Description = "Signer name.")]
        public string SignerName;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "Session status.")]
        public string Status;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC completion time (NullDate when pending).")]
        public DateTime CompletedAt;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Evidence Id (when COMPLETED).")]
        public string EvidenceId;
    }

    [OSStructure(Description = "Result of GetEnvelope.")]
    public struct EnvelopeDetails
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Envelope Id.")]
        public string EnvelopeId;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "CREATED, ACTIVE, COMPLETED, CANCELLED or EXPIRED.")]
        public string Status;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "PARALLEL or SEQUENTIAL.")]
        public string SigningMode;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Expected number of signers.")]
        public int TotalSigners;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Signer sessions added so far.")]
        public int AddedSessions;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Signer sessions completed.")]
        public int CompletedSessions;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "SHA-256 of the document.")]
        public string DocumentHash;

        [OSStructureField(DataType = OSDataType.Text, Length = 4000, Description = "Pre-signed URL of the combined signed PDF (only when all sessions completed; expires). Prefer GetCombinedDocument.")]
        public string CombinedSignedPdfUrl;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC creation time.")]
        public DateTime CreatedAt;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC last update.")]
        public DateTime UpdatedAt;

        [OSStructureField(DataType = OSDataType.DateTime, Description = "UTC deadline.")]
        public DateTime ExpiresAt;

        [OSStructureField(Description = "Signer sessions.")]
        public List<EnvelopeSessionSummary> Sessions;
    }

    [OSStructure(Description = "Result of CancelEnvelope. Signatures already completed are preserved.")]
    public struct CancelledEnvelope
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Envelope Id.")]
        public string EnvelopeId;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "CANCELLED.")]
        public string Status;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Pending sessions cancelled now.")]
        public int CancelledCount;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Sessions already signed, preserved intact.")]
        public int PreservedSignedCount;

        [OSStructureField(DataType = OSDataType.Boolean, Description = "True when the envelope was already cancelled (idempotent call).")]
        public bool AlreadyCancelled;
    }

    [OSStructure(Description = "A downloaded document.")]
    public struct DocumentFile
    {
        [OSStructureField(DataType = OSDataType.BinaryData, Description = "File content. ODC limits custom code outputs to 5.5 MB; larger files fail with PAYLOAD_TOO_LARGE and DownloadUrl is still returned.")]
        public byte[] Content;

        [OSStructureField(DataType = OSDataType.Text, Length = 250, Description = "File name suggestion.")]
        public string FileName;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "MIME type (application/pdf, application/pkcs7-signature...).")]
        public string ContentType;

        [OSStructureField(DataType = OSDataType.LongInteger, Description = "Size in bytes.")]
        public long SizeBytes;

        [OSStructureField(DataType = OSDataType.Text, Length = 4000, Description = "The pre-signed URL the file was fetched from (short-lived, about 1 hour). Treat it as confidential.")]
        public string DownloadUrl;

        [OSStructureField(DataType = OSDataType.Integer, Description = "GetCombinedDocument only: number of signatures in the combined stamp.")]
        public int SignerCount;
    }
}
