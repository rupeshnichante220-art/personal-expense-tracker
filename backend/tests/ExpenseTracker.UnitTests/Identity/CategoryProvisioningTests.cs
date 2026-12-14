using ExpenseTracker.Ledger.Categories;
using ExpenseTracker.Persistence;
using ExpenseTracker.UnitTests.Support;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.UnitTests.Identity;

public class CategoryProvisioningTests
{
    [Fact] // CAT-FR-01: exactly seven, in the specified names, all owned by the new user, nothing saved by the provisioner itself
    public async Task Adds_the_seven_default_categories_for_the_user_without_saving()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=unused").Options;
        await using var db = new AppDbContext(options);
        var userId = Guid.NewGuid();

        await new CategoryProvisioning(db, new FakeClock()).ProvisionDefaultCategoriesAsync(userId, CancellationToken.None);

        var added = db.ChangeTracker.Entries<ExpenseTracker.Persistence.Entities.Category>().Select(e => e.Entity).ToList();
        Assert.Equal(["Food", "Travel", "Shopping", "Bills", "Entertainment", "Healthcare", "Other"], added.Select(c => c.Name));
        Assert.All(added, c => Assert.Equal(userId, c.UserId));
        Assert.Equal(7, added.Select(c => c.Id).Distinct().Count());
        Assert.All(db.ChangeTracker.Entries(), e => Assert.Equal(EntityState.Added, e.State)); // the caller owns SaveChanges
    }
}
