namespace ExpenseTracker.SharedKernel.Errors;

/// <summary>Stable machine-readable error codes (technical-design.md section 8.4).</summary>
public static class ErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string BadRequest = "BAD_REQUEST";
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string Forbidden = "FORBIDDEN";
    public const string NotFound = "NOT_FOUND";
    public const string MethodNotAllowed = "METHOD_NOT_ALLOWED";
    public const string UnsupportedMediaType = "UNSUPPORTED_MEDIA_TYPE";
    public const string EmailAlreadyRegistered = "EMAIL_ALREADY_REGISTERED";
    public const string RefreshInProgress = "REFRESH_IN_PROGRESS";
    public const string RateLimited = "RATE_LIMITED";
    public const string InternalError = "INTERNAL_ERROR";
    public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
    public const string CategoryNameExists = "CATEGORY_NAME_EXISTS";
    public const string ReplacementRequired = "REPLACEMENT_REQUIRED";
    public const string NoReplacementAvailable = "NO_REPLACEMENT_AVAILABLE";
    public const string InvalidReplacement = "INVALID_REPLACEMENT";
}
