namespace ExpenseTracker.Identity.Configuration;

/// <summary>Session and token rules (technical-design.md 5.6). Bound from the "Auth" configuration section.</summary>
public sealed class AuthOptions
{
    public const string Section = "Auth";

    public int AccessTokenMinutes { get; set; } = 60;
    public int RefreshSlidingDays { get; set; } = 7;
    public int RefreshAbsoluteDays { get; set; } = 30;
    public int RefreshGraceSeconds { get; set; } = 10;
    public int ClockSkewSeconds { get; set; } = 30;
    public Argon2Options Argon2 { get; set; } = new();

    public TimeSpan AccessTokenLifetime => TimeSpan.FromMinutes(AccessTokenMinutes);
}

/// <summary>Argon2id cost. Defaults are the OWASP minimum profile; tune so one hash takes roughly 100-250 ms on the host.</summary>
public sealed class Argon2Options
{
    public int MemoryKiB { get; set; } = 19456;
    public int Iterations { get; set; } = 2;
    public int Parallelism { get; set; } = 1;
}

/// <summary>Bound from the "Jwt" section. The signing key comes from a secret store / environment, never from source control.</summary>
public sealed class JwtOptions
{
    public const string Section = "Jwt";
    public const int MinKeyBytes = 32; // 256 bits

    public string Issuer { get; set; } = "expense-tracker";
    public string Audience { get; set; } = "expense-tracker-web";
    public string SigningKey { get; set; } = "";
}

/// <summary>Rate limits (authentication.md 7.3; confirmed as defaults).</summary>
public sealed class RateLimitOptions
{
    public const string Section = "RateLimit";

    public int LoginFailuresPerEmailAndIp { get; set; } = 10;
    public int LoginFailuresPerIp { get; set; } = 50;
    public int LoginWindowMinutes { get; set; } = 15;
    public int RegisterPerIpPerHour { get; set; } = 5;
    public int RefreshPerMinute { get; set; } = 30;
}
