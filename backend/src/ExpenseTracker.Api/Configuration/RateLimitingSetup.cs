using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using ExpenseTracker.Api.Controllers;
using ExpenseTracker.Api.Http;
using ExpenseTracker.Identity.Configuration;
using ExpenseTracker.SharedKernel.Errors;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Api.Configuration;

/// <summary>
/// Register: per IP. Refresh: per session cookie (falling back to IP). Failed-login counting is separate
/// (ILoginThrottle) because the built-in limiter counts every request, not only failures.
/// Limits are read through IOptions so configuration is resolved when the app starts, not when it is built.
/// </summary>
public static class RateLimitingSetup
{
    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<RateLimitOptions>, ILoggerFactory>((o, limits, loggers) =>
        {
            var logger = loggers.CreateLogger("RateLimiting");
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            o.AddPolicy(AuthController.AuthRateLimitPolicyRegister, http =>
                RateLimitPartition.GetFixedWindowLimiter("register:" + ClientIp.Of(http), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.Value.RegisterPerIpPerHour,
                    Window = TimeSpan.FromHours(1),
                    QueueLimit = 0,
                }));

            o.AddPolicy(AuthController.AuthRateLimitPolicyRefresh, http =>
            {
                var cookie = http.Request.Cookies[CookiesOptions.RefreshCookieName];
                var key = string.IsNullOrEmpty(cookie)
                    ? "ip:" + ClientIp.Of(http)
                    : "rt:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cookie)))[..16];
                return RateLimitPartition.GetFixedWindowLimiter("refresh:" + key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.Value.RefreshPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                });
            });

            o.OnRejected = async (context, ct) =>
            {
                var wait = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? retry : TimeSpan.FromSeconds(60);
                logger.LogWarning("Rate limit hit. Path={Path} Ip={Ip}", context.HttpContext.Request.Path.Value, ClientIp.Of(context.HttpContext));
                await ErrorWriter.WriteAsync(context.HttpContext, AppError.RateLimited(wait));
            };
        });
        return services;
    }
}
