namespace ExpenseTracker.Identity;

public sealed record AuthenticatedUser(Guid Id, string FullName, string Email);

/// <summary>Outcome of register / login / refresh. The refresh token travels only in the cookie, never in the body.</summary>
public sealed record AuthTokens(
    AuthenticatedUser User,
    string AccessToken,
    int ExpiresInSeconds,
    string RefreshToken,
    DateTimeOffset RefreshExpiresAt);
