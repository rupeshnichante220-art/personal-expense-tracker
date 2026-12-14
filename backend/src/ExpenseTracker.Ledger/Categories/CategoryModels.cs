namespace ExpenseTracker.Ledger.Categories;

public sealed record CategoryView(Guid Id, string Name, int ExpenseCount, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// <param name="ReplacementCategoryId">Null when the category had no expenses (CAT-FR-17).</param>
public sealed record DeleteCategoryResult(Guid DeletedCategoryId, int ReassignedExpenseCount, Guid? ReplacementCategoryId);
