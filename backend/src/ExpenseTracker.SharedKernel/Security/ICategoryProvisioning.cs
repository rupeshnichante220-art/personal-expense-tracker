namespace ExpenseTracker.SharedKernel.Security;

/// <summary>
/// Seam between Identity and Ledger (technical-design.md 4.3 / 5.3). Implementations add the seven
/// default categories to the shared AppDbContext; the caller owns the transaction and SaveChanges,
/// so user, categories and session commit or roll back together (AUTH-FR-07).
/// Phase 1 registers a no-op; Phase 2 (Ledger) replaces it.
/// </summary>
public interface ICategoryProvisioning
{
    Task ProvisionDefaultCategoriesAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class NoOpCategoryProvisioning : ICategoryProvisioning
{
    public Task ProvisionDefaultCategoriesAsync(Guid userId, CancellationToken cancellationToken) => Task.CompletedTask;
}
