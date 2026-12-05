using OutSystems.ExternalLibraries.SDK;

namespace SignDocsBrasil.OutSystems.Structures
{
    /// <summary>
    /// Result envelope returned by every SignDocs Brasil action (except VerifyWebhookSignature).
    /// Actions never throw for API or network errors: check <see cref="Success"/> instead.
    /// </summary>
    [OSStructure(Description = "Outcome of a SignDocs Brasil call. Actions do not throw on API/network errors: check Success, then HttpStatus/ErrorCode/ErrorDetail.")]
    public struct Outcome
    {
        [OSStructureField(DataType = OSDataType.Boolean, Description = "True when the call succeeded (HTTP 2xx and a valid response).", IsMandatory = true)]
        public bool Success;

        [OSStructureField(DataType = OSDataType.Integer, Description = "HTTP status returned by the SignDocs API. 0 when no HTTP response was received (invalid input, network error, timeout).", IsMandatory = true)]
        public int HttpStatus;

        [OSStructureField(DataType = OSDataType.Text, Length = 100, Description = "Stable machine-readable code. The API 'code' field when present (e.g. SIGNER_TURN); otherwise one of BAD_REQUEST, UNAUTHORIZED, FORBIDDEN, NOT_FOUND, CONFLICT, UNPROCESSABLE_ENTITY, RATE_LIMITED, SERVER_ERROR, SERVICE_UNAVAILABLE, HTTP_ERROR, INVALID_INPUT, AUTH_FAILED, NETWORK_ERROR, TIMEOUT, INVALID_RESPONSE, PAYLOAD_TOO_LARGE. Empty on success.", IsMandatory = false)]
        public string ErrorCode;

        [OSStructureField(DataType = OSDataType.Text, Length = 2000, Description = "Human-readable explanation (RFC 7807 'detail', or a client-side message). Empty on success. May be shown to the signer only if you wrote the message yourself; do not show raw API details to end users without review.", IsMandatory = false)]
        public string ErrorDetail;

        [OSStructureField(DataType = OSDataType.Text, Length = 200, Description = "RFC 7807 'title' (e.g. Not Found). Empty on success.", IsMandatory = false)]
        public string ErrorTitle;

        [OSStructureField(DataType = OSDataType.Boolean, Description = "True when retrying the same request later is expected to be safe (API 'retryable', or 429/502/503/504/network/timeout).", IsMandatory = false)]
        public bool Retryable;

        [OSStructureField(DataType = OSDataType.Integer, Description = "Seconds to wait before retrying, from the Retry-After header (429/503). 0 when not provided.", IsMandatory = false)]
        public int RetryAfterSeconds;

        internal static Outcome Ok(int httpStatus) => new Outcome
        {
            Success = true,
            HttpStatus = httpStatus,
            ErrorCode = string.Empty,
            ErrorDetail = string.Empty,
            ErrorTitle = string.Empty,
        };

        internal static Outcome Fail(int httpStatus, string code, string detail, string title = "", bool retryable = false, int retryAfterSeconds = 0) => new Outcome
        {
            Success = false,
            HttpStatus = httpStatus,
            ErrorCode = code ?? string.Empty,
            ErrorDetail = detail ?? string.Empty,
            ErrorTitle = title ?? string.Empty,
            Retryable = retryable,
            RetryAfterSeconds = retryAfterSeconds,
        };
    }
}
