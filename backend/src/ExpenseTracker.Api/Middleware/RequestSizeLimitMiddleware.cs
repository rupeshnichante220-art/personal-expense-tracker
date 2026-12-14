using ExpenseTracker.Api.Http;
using ExpenseTracker.SharedKernel.Errors;

namespace ExpenseTracker.Api.Middleware;

/// <summary>Rejects oversized bodies before any parsing (EC-09). Kestrel enforces the same limit for chunked bodies.</summary>
public sealed class RequestSizeLimitMiddleware(RequestDelegate next)
{
    public const int MaxBodyBytes = 16 * 1024;

    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.ContentLength is > MaxBodyBytes)
            return ErrorWriter.WriteAsync(context, AppError.BadRequest());
        return next(context);
    }
}
