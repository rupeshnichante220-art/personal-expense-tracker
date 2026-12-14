using ExpenseTracker.Identity.Configuration;
using ExpenseTracker.Identity.Passwords;
using ExpenseTracker.Identity.Sessions;
using ExpenseTracker.Identity.Throttling;
using ExpenseTracker.Identity.Tokens;
using ExpenseTracker.SharedKernel.Security;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ExpenseTracker.Identity;

public static class IdentityServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AuthOptions>().Bind(configuration.GetSection(AuthOptions.Section))
            .Validate(o => o.AccessTokenMinutes > 0 && o.RefreshSlidingDays > 0 && o.RefreshAbsoluteDays >= o.RefreshSlidingDays
                           && o.RefreshGraceSeconds >= 0 && o.ClockSkewSeconds >= 0, "Auth options are inconsistent.")
;
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.Section));
        services.AddOptions<RateLimitOptions>().Bind(configuration.GetSection(RateLimitOptions.Section));

        services.TryAddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddSingleton<ILoginThrottle, LoginThrottle>();
        // Phase 1 stub; Ledger (Phase 2) registers the real implementation instead.
        services.TryAddScoped<ICategoryProvisioning, NoOpCategoryProvisioning>();
        services.AddScoped<ISessionValidator, SessionValidator>();
        services.AddScoped<SessionCleanup>();
        services.AddScoped<AuthService>();
        return services;
    }
}
