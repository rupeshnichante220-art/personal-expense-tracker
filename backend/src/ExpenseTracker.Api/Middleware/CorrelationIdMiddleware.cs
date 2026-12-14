using System.Text.RegularExpressions;

namespace ExpenseTracker.Api.Middleware;

/// <summary>Gives every request a trace id, returned to the client as <c>traceId</c> and written to every log entry.</summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";

    [GeneratedRegex("^[A-Za-z0-9-]{8,64}$")]
    private static partial Regex Safe();

    public async Task InvokeAsync(HttpContext context)
    {
        // Accept a caller-supplied id only if it is harmless to log (no log forging).
        var incoming = context.Request.Headers[HeaderName].FirstOrDefault();
        context.TraceIdentifier = incoming is not null && Safe().IsMatch(incoming) ? incoming : Guid.NewGuid().ToString("N");
        context.Response.Headers[HeaderName] = context.TraceIdentifier;

        using (logger.BeginScope(new Dictionary<string, object> { ["TraceId"] = context.TraceIdentifier }))
            await next(context);
    }
}
