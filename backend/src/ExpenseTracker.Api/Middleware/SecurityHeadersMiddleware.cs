namespace ExpenseTracker.Api.Middleware;

/// <summary>Security headers and no-store caching on every API response (technical-design.md S-09).</summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var h = context.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["Referrer-Policy"] = "no-referrer";
            h["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
            h["Permissions-Policy"] = "geolocation=(), camera=(), microphone=()";
            // Responses carry tokens and personal data: never cacheable.
            h.CacheControl = "no-store";
            h.Pragma = "no-cache";
            return Task.CompletedTask;
        });
        return next(context);
    }
}
