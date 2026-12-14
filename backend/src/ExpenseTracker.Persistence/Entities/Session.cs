namespace ExpenseTracker.Persistence.Entities;

/// <summary>Server-side record behind one login: the access token's <c>sid</c> and the refresh-token lineage (Q-04).</summary>
public class Session
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>SHA-256 (32 bytes) of the current refresh token.</summary>
    public byte[] RefreshTokenHash { get; set; } = [];
    /// <summary>Hash of the token replaced by the latest rotation (reuse detection / grace window).</summary>
    public byte[]? PreviousRefreshTokenHash { get; set; }
    public DateTimeOffset? RotatedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastRefreshedAt { get; set; }
    /// <summary>Sliding limit, never after <see cref="AbsoluteExpiresAt"/>.</summary>
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset AbsoluteExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
