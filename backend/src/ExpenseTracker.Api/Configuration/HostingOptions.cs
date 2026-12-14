namespace ExpenseTracker.Api.Configuration;

/// <summary>Deployment switches. Defaults are the secure production values; Development overrides them.</summary>
public sealed class HostingOptions
{
    public const string Section = "Hosting";

    /// <summary>HTTPS redirection and HSTS (NFR-01). Off only for local development and tests.</summary>
    public bool RequireHttps { get; set; } = true;

    /// <summary>
    /// Trust X-Forwarded-For/-Proto from a reverse proxy. Enable ONLY when the API is reachable solely through
    /// that proxy; otherwise a client could spoof its IP and bypass rate limits.
    /// </summary>
    public bool UseForwardedHeaders { get; set; }

    /// <summary>Extra origins allowed to call the cookie endpoints (refresh, logout). Same origin is always allowed.</summary>
    public string[] AllowedOrigins { get; set; } = [];
}

public sealed class CookiesOptions
{
    public const string Section = "Cookies";
    public const string RefreshCookieName = "rt";
    public const string RefreshCookiePath = "/api/auth";

    /// <summary>True except for an explicit local-development override (technical-design.md 5.6).</summary>
    public bool Secure { get; set; } = true;
}
