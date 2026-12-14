using ExpenseTracker.Api.Http;
using ExpenseTracker.Identity.Configuration;
using ExpenseTracker.Identity.Sessions;
using ExpenseTracker.Identity.Tokens;
using ExpenseTracker.SharedKernel.Errors;
using ExpenseTracker.SharedKernel.Security;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Api.Authentication;

public static class JwtAuthenticationSetup
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Configured lazily through DI so configuration (and test overrides) is read when first needed.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, IOptions<AuthOptions>, IClock>((o, jwt, auth, clock) =>
            {
                o.MapInboundClaims = false;       // keep "sub" and "sid" as issued
                o.SaveToken = false;
                o.RequireHttpsMetadata = false;   // HTTPS is enforced at the host, not by metadata discovery
                o.TokenValidationParameters = TokenValidation.Create(jwt.Value, auth.Value, clock);
                o.Events = new JwtBearerEvents
                {
                    OnTokenValidated = OnTokenValidated,
                    OnChallenge = OnChallenge,
                };
            });

        // Deny by default: every endpoint needs an authenticated user unless it is explicitly anonymous.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    /// <summary>Signature and lifetime are already valid; now the server-side session must be active (AC-05, AUTH-BR-04).</summary>
    private static async Task OnTokenValidated(TokenValidatedContext context)
    {
        var sub = context.Principal?.FindFirst(TokenService.SubjectClaim)?.Value;
        var sid = context.Principal?.FindFirst(TokenService.SessionClaim)?.Value;
        if (!Guid.TryParse(sub, out var userId) || !Guid.TryParse(sid, out var sessionId))
        {
            context.Fail("Token has no user or session.");
            return;
        }
        var validator = context.HttpContext.RequestServices.GetRequiredService<ISessionValidator>();
        if (!await validator.IsActiveAsync(sessionId, userId, context.HttpContext.RequestAborted))
            context.Fail("Session is not active.");
    }

    /// <summary>One generic 401 for missing, malformed, expired, tampered and revoked credentials (E-12 to E-15).</summary>
    private static Task OnChallenge(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        context.Response.Headers.WWWAuthenticate = "Bearer";
        return ErrorWriter.WriteAsync(context.HttpContext, AppError.Unauthenticated());
    }
}
