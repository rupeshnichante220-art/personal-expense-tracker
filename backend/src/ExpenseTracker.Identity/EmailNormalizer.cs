namespace ExpenseTracker.Identity;

/// <summary>Emails are compared case-insensitively after trimming and stored in lower case (BR-23, AUTH-BR-01).</summary>
public static class EmailNormalizer
{
    public static string Normalize(string? email) => (email ?? "").Trim().ToLowerInvariant();
}
