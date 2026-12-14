namespace ExpenseTracker.Api.Http;

public static class ClientIp
{
    /// <summary>Peer address. Behind a reverse proxy, forwarded-header handling (Hosting:UseForwardedHeaders) makes this the real client.</summary>
    public static string Of(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
