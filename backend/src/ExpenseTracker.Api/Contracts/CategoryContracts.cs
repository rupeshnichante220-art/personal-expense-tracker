namespace ExpenseTracker.Api.Contracts;

/// <summary>Only the name is read. Any id, userId or timestamp in the body is ignored (CAT-FR-23).</summary>
public sealed class CategoryRequest
{
    public string? Name { get; set; }
}

public sealed record CategoryResponse(Guid Id, string Name, int ExpenseCount, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record CategoryListResponse(IReadOnlyList<CategoryResponse> Items);
public sealed record DeleteCategoryResponse(Guid DeletedCategoryId, int ReassignedExpenseCount, Guid? ReplacementCategoryId);
