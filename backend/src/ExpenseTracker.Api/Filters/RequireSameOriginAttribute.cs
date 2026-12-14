using ExpenseTracker.Api.Configuration;
using ExpenseTracker.Api.Contracts;
using ExpenseTracker.Api.Http;
using ExpenseTracker.SharedKernel.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Api.Filters;

/// <summary>
/// Extra CSRF defence for the two cookie-authenticated endpoints (refresh, logout; technical-design.md 9.3).
/// A request that carries an Origin header from another site is refused. SameSite=Strict already keeps the
/// cookie off cross-site requests; this is a second layer. Requests without Origin (non-browser clients) pass.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireSameOriginAttribute : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        var origin = request.Headers.Origin.FirstOrDefault();
        if (!string.IsNullOrEmpty(origin))
        {
            var allowed = context.HttpContext.RequestServices.GetRequiredService<IOptions<HostingOptions>>().Value.AllowedOrigins;
            var own = $"{request.Scheme}://{request.Host}";
            var ok = string.Equals(origin, own, StringComparison.OrdinalIgnoreCase)
                     || allowed.Contains(origin, StringComparer.OrdinalIgnoreCase);
            if (!ok)
            {
                var error = AppError.Forbidden();
                ErrorWriter.ApplyHeaders(context.HttpContext.Response, error);
                context.Result = new ObjectResult(ErrorWriter.ToBody(error, context.HttpContext.TraceIdentifier)) { StatusCode = error.Status };
                return;
            }
        }
        await next();
    }
}
