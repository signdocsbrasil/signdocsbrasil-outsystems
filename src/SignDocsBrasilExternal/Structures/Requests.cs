using OutSystems.ExternalLibraries.SDK;

namespace SignDocsBrasil.OutSystems.Structures
{
    /// <summary>Signer data. Name, UserExternalId and Cpf or Cnpj are required.</summary>
    [OSStructure(Description = "Signer data. Required: Name, UserExternalId and Cpf or Cnpj (digits only).")]
    public struct Signer
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 250, Description = "Signer's full name.", IsMandatory = true)]
        public string Name;

        [OSStructureField(DataType = OSDataType.Text, Length = 250, Description = "Your own identifier for this person (e.g. the user Id in your app).", IsMandatory = true)]
        public string UserExternalId;

        [OSStructureField(DataType = OSDataType.Text, Length = 11, Description = "CPF, 11 digits, no punctuation. Required when Cnpj is empty.", IsMandatory = false)]
        public string Cpf;

        [OSStructureField(DataType = OSDataType.Text, Length = 14, Description = "CNPJ, 14 digits, no punctuation. Required when Cpf is empty.", IsMandatory = false)]
        public string Cnpj;

        [OSStructureField(DataType = OSDataType.Email, Length = 250, Description = "Signer's e-mail. Required for OTP by e-mail and for the invite e-mail.", IsMandatory = false)]
        public string Email;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "Phone in E.164 format (e.g. +5511999998888). Required for OTP by SMS/WhatsApp or DeliverVia whatsapp.", IsMandatory = false)]
        public string Phone;

        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "OTP channel: email (default), sms or whatsapp. Leave empty for the API default.", IsMandatory = false)]
        public string OtpChannel;
    }

    /// <summary>Optional free metadata entry (key/value).</summary>
    [OSStructure(Description = "Free metadata entry. Keys up to 256 chars, values up to 1024 chars.")]
    public struct MetadataEntry
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 256, Description = "Key.", IsMandatory = true)]
        public string Key;

        [OSStructureField(DataType = OSDataType.Text, Length = 1024, Description = "Value.", IsMandatory = true)]
        public string Value;
    }

    /// <summary>Input of CreateSigningSession (Assinatura Expressa, one signer).</summary>
    [OSStructure(Description = "Request for CreateSigningSession (single signer, hosted signing page).")]
    public struct SigningSessionRequest
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 50, Description = "DOCUMENT_SIGNATURE (default when empty) or ACTION_AUTHENTICATION.", IsMandatory = false)]
        public string Purpose;

        [OSStructureField(DataType = OSDataType.Text, Length = 50, Description = "Verification profile: CLICK_ONLY, CLICK_PLUS_OTP, BIOMETRIC, BIOMETRIC_PLUS_OTP, DIGITAL_CERTIFICATE, BIOMETRIC_SERPRO, BIOMETRIC_SERPRO_AUTO_FALLBACK, BIOMETRIC_DOCUMENT_FALLBACK. Biometric profiles require a provisioned biometric quota.", IsMandatory = true)]
        public string PolicyProfile;

        [OSStructureField(Description = "The signer.", IsMandatory = true)]
        public Signer Signer;

        [OSStructureField(DataType = OSDataType.BinaryData, Description = "Document content (PDF recommended). API limit is 10 MB, but ODC limits custom code inputs to 5.5 MB in total, so keep documents well below 5 MB.", IsMandatory = false)]
        public byte[] DocumentContent;

        [OSStructureField(DataType = OSDataType.Text, Length = 250, Description = "Document file name, e.g. contrato.pdf.", IsMandatory = false)]
        public string DocumentFilename;

        [OSStructureField(DataType = OSDataType.Text, Length = 250, Description = "Requester name. When OwnerEmail is set and differs from the signer e-mail, SignDocs e-mails the invite to the signer and notifies the owner on completion.", IsMandatory = false)]
        public string OwnerName;

        [OSStructureField(DataType = OSDataType.Email, Length = 250, Description = "Requester e-mail. Leave empty to deliver the signing link yourself (no invite e-mail is sent).", IsMandatory = false)]
        public string OwnerEmail;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Session lifetime in minutes, 5 to 1440. 0 = API default (60).", IsMandatory = false)]
        public int ExpiresInMinutes;

        [OSStructureField(DataType = OSDataType.Text, Length = 10, Description = "Signing page language: pt-BR (default), en or es.", IsMandatory = false)]
        public string Locale;

        [OSStructureField(DataType = OSDataType.Text, Length = 2000, Description = "HTTPS URL the signer returns to after completion (session_id is appended).", IsMandatory = false)]
        public string ReturnUrl;

        [OSStructureField(DataType = OSDataType.Text, Length = 2000, Description = "HTTPS URL the signer returns to on cancellation.", IsMandatory = false)]
        public string CancelUrl;

        [OSStructureField(Description = "Channels SignDocs uses to deliver the link: email and/or whatsapp (WhatsApp is enabled per tenant on request). Empty = legacy behaviour (invite e-mail only, subject to the Owner rule).", IsMandatory = false)]
        public List<string> DeliverVia;

        [OSStructureField(Description = "Free metadata (shown to the signer in some screens: never put other people's data here).", IsMandatory = false)]
        public List<MetadataEntry> Metadata;
    }

    /// <summary>Input of CreateEnvelope (multi-signer, one document).</summary>
    [OSStructure(Description = "Request for CreateEnvelope (one document, 2 to 100 signers).")]
    public struct EnvelopeRequest
    {
        [OSStructureField(DataType = OSDataType.Text, Length = 20, Description = "PARALLEL (everyone signs at the same time) or SEQUENTIAL (in SignerIndex order; SignDocs defers later invites until each signer's turn).", IsMandatory = true)]
        public string SigningMode;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Total number of signers, 2 to 100.", IsMandatory = true)]
        public int TotalSigners;

        [OSStructureField(DataType = OSDataType.BinaryData, Description = "Document content. API limit 10 MB; ODC custom code inputs are limited to 5.5 MB in total.", IsMandatory = true)]
        public byte[] DocumentContent;

        [OSStructureField(DataType = OSDataType.Text, Length = 250, Description = "Document file name.", IsMandatory = false)]
        public string DocumentFilename;

        [OSStructureField(DataType = OSDataType.Text, Length = 250, Description = "Requester name (see SigningSessionRequest.OwnerName).", IsMandatory = false)]
        public string OwnerName;

        [OSStructureField(DataType = OSDataType.Email, Length = 250, Description = "Requester e-mail. When set, each signer whose e-mail differs gets an invite e-mail.", IsMandatory = false)]
        public string OwnerEmail;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Envelope deadline in minutes, 5 to 10080 (7 days). 0 = API default (4320).", IsMandatory = false)]
        public int ExpiresInMinutes;

        [OSStructureField(DataType = OSDataType.Text, Length = 10, Description = "pt-BR (default), en or es.", IsMandatory = false)]
        public string Locale;

        [OSStructureField(DataType = OSDataType.Text, Length = 2000, Description = "Default return URL after each signature.", IsMandatory = false)]
        public string ReturnUrl;

        [OSStructureField(DataType = OSDataType.Text, Length = 2000, Description = "Default cancel URL.", IsMandatory = false)]
        public string CancelUrl;

        [OSStructureField(Description = "Free metadata.", IsMandatory = false)]
        public List<MetadataEntry> Metadata;
    }

    /// <summary>Input of AddEnvelopeSigner.</summary>
    [OSStructure(Description = "Request for AddEnvelopeSigner.")]
    public struct EnvelopeSignerRequest
    {
        [OSStructureField(DataType = OSDataType.Integer, Description = "Signer position, starting at 1. Defines the order in SEQUENTIAL envelopes.", IsMandatory = true)]
        public int SignerIndex;

        [OSStructureField(DataType = OSDataType.Text, Length = 50, Description = "Verification profile (e.g. CLICK_ONLY, CLICK_PLUS_OTP, DIGITAL_CERTIFICATE).", IsMandatory = true)]
        public string PolicyProfile;

        [OSStructureField(Description = "The signer.", IsMandatory = true)]
        public Signer Signer;

        [OSStructureField(DataType = OSDataType.Text, Length = 2000, Description = "Overrides the envelope return URL for this signer.", IsMandatory = false)]
        public string ReturnUrl;

        [OSStructureField(DataType = OSDataType.Text, Length = 2000, Description = "Overrides the envelope cancel URL for this signer.", IsMandatory = false)]
        public string CancelUrl;

        [OSStructureField(Description = "Channels for this signer: email and/or whatsapp. Empty = invite e-mail only (when the envelope has an owner).", IsMandatory = false)]
        public List<string> DeliverVia;

        [OSStructureField(Description = "Free metadata for this session.", IsMandatory = false)]
        public List<MetadataEntry> Metadata;
    }
}
