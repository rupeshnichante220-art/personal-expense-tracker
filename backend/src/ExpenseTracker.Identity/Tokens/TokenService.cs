using System.Security.Cryptography;
using System.Text;
using ExpenseTracker.Identity.Configuration;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ExpenseTracker.Identity.Tokens;

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessToken CreateAccessToken(Guid userId, Guid sessionId);
    string GenerateRefreshToken();
    byte[] HashRefreshToken(string refreshToken);
    /// <summary>Reads the session id from a correctly signed access token even if it has expired (logout, AUTH-FR-28).</summary>
    Task<Guid?> TryReadSessionIdIgnoringLifetimeAsync(string accessToken);
}

public sealed class TokenService(IOptions<JwtOptions> jwt, IOptions<AuthOptions> auth, IClock clock) : ITokenService
{
    public const string SubjectClaim = "sub";
    public const string SessionClaim = "sid";

    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken CreateAccessToken(Guid userId, Guid sessionId)
    {
        var now = clock.UtcNow;
        var expires = now + auth.Value.AccessTokenLifetime;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Value.Issuer,
            Audience = jwt.Value.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            // Only ids: no name, email or other personal data inside the token (authentication.md 7.5).
            Claims = new Dictionary<string, object>
            {
                [SubjectClaim] = userId.ToString(),
                [SessionClaim] = sessionId.ToString(),
            },
            SigningCredentials = new SigningCredentials(TokenValidation.SigningKey(jwt.Value), SecurityAlgorithms.HmacSha256),
        };
        return new AccessToken(_handler.CreateToken(descriptor), expires);
    }

    /// <summary>32 random bytes, base64url (256 bits: cannot be guessed, so a plain SHA-256 hash is enough to store).</summary>
    public string GenerateRefreshToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    public byte[] HashRefreshToken(string refreshToken) => SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));

    public async Task<Guid?> TryReadSessionIdIgnoringLifetimeAsync(string accessToken)
    {
        var parameters = TokenValidation.Create(jwt.Value, auth.Value, clock, validateLifetime: false);
        var result = await _handler.ValidateTokenAsync(accessToken, parameters);
        if (!result.IsValid) return null;
        // Raw payload claims: independent of any inbound claim-type mapping.
        var sid = result.Claims.TryGetValue(SessionClaim, out var value) ? value?.ToString() : null;
        return Guid.TryParse(sid, out var id) ? id : null;
    }
}

/// <summary>Single definition of how access tokens are validated, used by the bearer middleware and by logout.</summary>
public static class TokenValidation
{
    public static SymmetricSecurityKey SigningKey(JwtOptions jwt) => new(Encoding.UTF8.GetBytes(jwt.SigningKey));

    public static TokenValidationParameters Create(JwtOptions jwt, AuthOptions auth, IClock clock, bool validateLifetime = true)
    {
        var skew = TimeSpan.FromSeconds(auth.ClockSkewSeconds);
        return new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = SigningKey(jwt),
            RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256], // pinned: "none" and algorithm confusion are rejected
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            RequireExpirationTime = true,
            ValidateLifetime = validateLifetime,
            // Lifetime is judged by IClock (not the system clock) with the configured tolerance, so tests and rules agree.
            // Only set when lifetime is checked: a non-null validator can run even with ValidateLifetime=false.
            LifetimeValidator = !validateLifetime ? null : (notBefore, expires, _, _) =>
            {
                if (expires is null) return false;
                var now = clock.UtcNow.UtcDateTime;
                if (now > expires.Value + skew) return false;
                if (notBefore is not null && now < notBefore.Value - skew) return false;
                return true;
            },
            ClockSkew = TimeSpan.Zero, // handled in LifetimeValidator
        };
    }
}
