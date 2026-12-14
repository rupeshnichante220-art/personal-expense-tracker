namespace ExpenseTracker.Persistence.Entities;

/// <summary>
/// SRS entity Expense. The table exists in the M2 migration because category deletion (reassignment, AC-09) and the
/// owner-match constraint (AC-23) need it. Expense behaviour (create, edit, list, delete) belongs to M3 and is not built yet.
/// </summary>
public class Expense
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid CategoryId { get; set; }
    public string Title { get; set; } = "";
    public decimal Amount { get; set; }
    public DateOnly ExpenseDate { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
