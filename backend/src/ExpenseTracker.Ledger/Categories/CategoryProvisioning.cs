using ExpenseTracker.Persistence;
using ExpenseTracker.Persistence.Entities;
using ExpenseTracker.SharedKernel.Security;
using ExpenseTracker.SharedKernel.Time;

namespace ExpenseTracker.Ledger.Categories;

/// <summary>
/// Creates the seven default categories for a new user (CAT-FR-01). It only adds them to the shared DbContext:
/// the registration transaction in Identity saves them together with the user and session, so they all succeed or fail as one (AUTH-FR-07).
/// </summary>
public sealed class CategoryProvisioning(AppDbContext db, IClock clock) : ICategoryProvisioning
{
    public static readonly IReadOnlyList<string> DefaultNames =
        ["Food", "Travel", "Shopping", "Bills", "Entertainment", "Healthcare", "Other"];

    public Task ProvisionDefaultCategoriesAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        foreach (var name in DefaultNames)
            db.Categories.Add(new Category { Id = Guid.NewGuid(), UserId = userId, Name = name, CreatedAt = now, UpdatedAt = now });
        return Task.CompletedTask;
    }
}
