using ExpenseTracker.Api.Http;
using ExpenseTracker.Persistence;
using ExpenseTracker.SharedKernel.Errors;

namespace ExpenseTracker.Api.Middleware;

/// <summary>
/// Last line of defence: every unexpected failure becomes the standard error body with a trace id and no detail
/// (technical-design.md 10.1). A temporary database problem is a 503, never a credential failure (E-19, E-20).
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = 499; // client went away; nothing to report
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            AppError error;
            if (ex is BadHttpRequestException)
            {
                logger.LogInformation("Bad request: {Message}", ex.Message);
                error = AppError.BadRequest();
            }
            else if (DbErrors.IsUnavailable(ex))
            {
                logger.LogWarning(ex, "Database unavailable.");
                error = new AppError(ErrorCodes.ServiceUnavailable, 503, "We could not complete your request. Please try again.");
            }
            else
            {
                logger.LogError(ex, "Unhandled exception.");
                error = new AppError(ErrorCodes.InternalError, 500, "Something went wrong. Please try again.");
            }
            context.Response.Clear();
            await ErrorWriter.WriteAsync(context, error);
        }
    }
}
