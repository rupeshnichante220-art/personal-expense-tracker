namespace ExpenseTracker.Persistence.Entities;

/// <summary>A user's own expense category (SRS entity Category, BR-04, BR-05). Defaults are plain copies with no special status (CAT-FR-02).</summary>
public class Category
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>Stored trimmed, 1 to 50 characters. Uniqueness ignores case (ux_categories_user_lowername).</summary>
    public string Name { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
