using ExpenseTracker.Api.Contracts;
using ExpenseTracker.SharedKernel.Errors;

namespace ExpenseTracker.Api.Http;

/// <summary>Builds the one error shape every failure uses (technical-design.md 8.4).</summary>
public static class ErrorWriter
{
    public static ErrorBody ToBody(AppError error, string traceId) =>
        new(new ErrorDetail(
            error.Code,
            error.Message,
            error.Fields?.Select(f => new FieldErrorDto(f.Field, f.Message)).ToList(),
            traceId));

    public static void ApplyHeaders(HttpResponse response, AppError error)
    {
        if (error.RetryAfter is { } wait)
            response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds)).ToString();
    }

    /// <summary>For middleware, which has no controller to return an ObjectResult.</summary>
    public static async Task WriteAsync(HttpContext context, AppError error)
    {
        context.Response.StatusCode = error.Status;
        ApplyHeaders(context.Response, error);
        await context.Response.WriteAsJsonAsync(ToBody(error, context.TraceIdentifier), context.RequestAborted);
    }

    /// <summary>Error for a bare status code that nothing else described (unknown route, wrong method, ...).</summary>
    public static AppError FromStatus(int status) => status switch
    {
        401 => AppError.Unauthenticated(),
        403 => AppError.Forbidden(),
        404 => new AppError(ErrorCodes.NotFound, 404, "The requested resource was not found."),
        405 => new AppError(ErrorCodes.MethodNotAllowed, 405, "This method is not allowed for the requested resource."),
        415 => new AppError(ErrorCodes.UnsupportedMediaType, 415, "The content type must be application/json."),
        429 => new AppError(ErrorCodes.RateLimited, 429, "Too many attempts. Try again later."),
        >= 500 => new AppError(ErrorCodes.InternalError, status, "Something went wrong. Please try again."),
        _ => AppError.BadRequest(),
    };
}
