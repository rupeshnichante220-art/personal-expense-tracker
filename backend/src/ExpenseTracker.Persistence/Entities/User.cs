namespace ExpenseTracker.Persistence.Entities;

/// <summary>Account owner (SRS entity User). Entities live in Persistence so the module projects
/// can depend on it without a cycle (modules reference only SharedKernel and Persistence).</summary>
public class User
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = "";
    /// <summary>Stored trimmed and lower-case (BR-23).</summary>
    public string Email { get; set; } = "";
    /// <summary>Encoded Argon2id hash. Never returned or logged (AC-03).</summary>
    public string PasswordHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
