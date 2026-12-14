namespace ExpenseTracker.SharedKernel.Errors;

public sealed record FieldError(string Field, string Message);

/// <summary>
/// An expected business failure. Carries the HTTP status so the API layer can map it
/// without a switch; services return it inside <see cref="Result{T}"/> instead of throwing.
/// </summary>
public sealed record AppError(
    string Code,
    int Status,
    string Message,
    IReadOnlyList<FieldError>? Fields = null,
    TimeSpan? RetryAfter = null)
{
    public static AppError Validation(IReadOnlyList<FieldError> fields) =>
        new(ErrorCodes.ValidationError, 400, "Please correct the highlighted fields.", fields);

    public static AppError BadRequest() =>
        new(ErrorCodes.BadRequest, 400, "The request could not be understood.");

    public static AppError Unauthenticated() =>
        new(ErrorCodes.Unauthenticated, 401, "Please log in to continue.");

    public static AppError InvalidCredentials() =>
        new(ErrorCodes.InvalidCredentials, 401, "Email or password is incorrect.");

    public static AppError EmailAlreadyRegistered() =>
        new(ErrorCodes.EmailAlreadyRegistered, 409, "This email is already registered.");

    public static AppError RefreshInProgress() =>
        new(ErrorCodes.RefreshInProgress, 409, "A session refresh is already in progress. Please retry.");

    public static AppError RateLimited(TimeSpan retryAfter) =>
        new(ErrorCodes.RateLimited, 429, "Too many attempts. Try again later.", null, retryAfter);

    public static AppError Forbidden() =>
        new(ErrorCodes.Forbidden, 403, "The request is not allowed.");
}
