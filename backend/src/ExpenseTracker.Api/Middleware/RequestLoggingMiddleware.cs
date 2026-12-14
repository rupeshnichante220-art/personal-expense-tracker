using System.Diagnostics;
using ExpenseTracker.Identity.Tokens;

namespace ExpenseTracker.Api.Middleware;

/// <summary>
/// One structured entry per request: method, path, status, duration, user and session ids.
/// Never the query string, body, headers, email, password or token (AUTH-BR-09, S-15).
/// </summary>
public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        try { await next(context); }
        finally
        {
            var status = context.Response.StatusCode;
            logger.Log(status >= 500 ? LogLevel.Error : LogLevel.Information,
                "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs} ms. UserId={UserId} SessionId={SessionId}",
                context.Request.Method,
                context.Request.Path.Value,
                status,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                context.User.FindFirst(TokenService.SubjectClaim)?.Value,
                context.User.FindFirst(TokenService.SessionClaim)?.Value);
        }
    }
}
