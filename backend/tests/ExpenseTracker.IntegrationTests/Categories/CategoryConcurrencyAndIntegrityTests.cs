using System.Net;
using ExpenseTracker.IntegrationTests.Support;
using ExpenseTracker.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ExpenseTracker.IntegrationTests.Categories;

[Collection(PostgresCollection.Name)]
public class CategoryConcurrencyAndIntegrityTests(PostgresFixture pg) : CategoryTestBase(pg)
{
    [Fact] // T-CAT-46, CAT-AC-05, EC-04
    public async Task Simultaneous_creates_of_the_same_name_give_one_success_and_one_row()
    {
        var (c, u) = await NewUser();
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Create(c, u, new { name = "Pets" })));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(7, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM categories WHERE user_id=@u AND lower(name)='pets'", ("u", u.UserId)));
    }

    [Fact] // T-CAT-26, EC-05
    public async Task Simultaneous_renames_to_the_same_name_give_one_winner()
    {
        var (c, u) = await NewUser();
        var ids = new[] { await IdOf(c, u, "Food"), await IdOf(c, u, "Travel"), await IdOf(c, u, "Bills") };
        var results = await Task.WhenAll(ids.Select(id => Rename(c, u, id, new { name = "Same" })));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(2, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact] // T-CAT-44, EC-08: opposite deletes are serialised; one completes, the other fails cleanly, nothing is orphaned
    public async Task Deleting_A_into_B_and_B_into_A_at_the_same_time_never_orphans_an_expense()
    {
        for (var round = 0; round < 5; round++)
        {
            var (c, u) = await NewUser();
            var a = await IdOf(c, u, "Food"); var b = await IdOf(c, u, "Travel");
            await SeedExpenses(u.UserId, a, 3); await SeedExpenses(u.UserId, b, 3);

            var results = await Task.WhenAll(Delete(c, u, a, b), Delete(c, u, b, a));
            var codes = results.Select(r => r.StatusCode).ToList();
            Assert.Equal(1, codes.Count(s => s == HttpStatusCode.OK));
            Assert.All(codes.Where(s => s != HttpStatusCode.OK), s => Assert.Contains(s, new[] { HttpStatusCode.NotFound, HttpStatusCode.BadRequest }));
            Assert.Equal(6, await TotalExpenses(u.UserId));
            Assert.Equal(0, await Orphans(u.UserId));
        }
    }

    [Fact] // T-CAT-45, CAT-AC-13, EC-09, I-20: an expense is written into A while A is being deleted
    public async Task An_expense_written_while_its_category_is_deleted_is_moved_or_rejected_never_orphaned()
    {
        for (var round = 0; round < 10; round++)
        {
            var (c, u) = await NewUser();
            var a = await IdOf(c, u, "Food"); var b = await IdOf(c, u, "Travel");
            await SeedExpenses(u.UserId, a, 1);

            var delete = Delete(c, u, a, b);
            var insert = Task.Run(async () =>
            {
                try { await SeedExpenses(u.UserId, a, 1); return true; }
                catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23503" }) { return false; }
            });
            await Task.WhenAll(delete, insert);
            var inserted = await insert;

            Assert.Equal(HttpStatusCode.OK, (await delete).StatusCode);
            Assert.Equal(0, await Orphans(u.UserId));
            Assert.Equal(inserted ? 2 : 1, await TotalExpenses(u.UserId));
        }
    }

    // ---- database constraints (AC-23, database-design I-03..I-13) ----

    [Fact] // T-CAT-47, I-03
    public async Task Database_rejects_an_expense_with_a_missing_category()
    {
        var (_, u) = await NewUser();
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => Insert(u.UserId, Guid.NewGuid()));
        Assert.Equal("fk_expenses_category_owner", ((PostgresException)ex.InnerException!).ConstraintName);
    }

    [Fact] // T-CAT-47, I-04, AC-23
    public async Task Database_rejects_an_expense_in_another_users_category()
    {
        var (_, u1) = await NewUser(); var (c2, u2) = await NewUser();
        var theirs = await IdOf(c2, u2, "Food");
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => Insert(u1.UserId, theirs));
        Assert.Equal("fk_expenses_category_owner", ((PostgresException)ex.InnerException!).ConstraintName);
    }

    [Fact] // I-07: the schema itself refuses to delete a category that still has expenses
    public async Task Database_refuses_to_delete_a_category_that_has_expenses()
    {
        var (c, u) = await NewUser();
        var food = await IdOf(c, u, "Food");
        await SeedExpenses(u.UserId, food, 1);
        await Assert.ThrowsAsync<PostgresException>(() => Exec($"DELETE FROM categories WHERE id = '{food}'"));
    }

    [Theory] // I-13 and the name check, straight at the table (bypassing the API)
    [InlineData("Food ")]            // not trimmed
    [InlineData("")]                 // empty
    [InlineData("a\u0007b")]         // control character
    public async Task Database_rejects_badly_formed_names(string name)
    {
        var (_, u) = await NewUser();
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => InsertCategory(u.UserId, name));
        Assert.Equal("ck_categories_name", ((PostgresException)ex.InnerException!).ConstraintName);
    }

    [Fact] // I-13
    public async Task Database_rejects_a_51_character_name()
    {
        var (_, u) = await NewUser();
        await Assert.ThrowsAsync<DbUpdateException>(() => InsertCategory(u.UserId, new string('a', 51)));
    }

    private Task<int> InsertCategory(Guid userId, string name) => WithDb(async db =>
    {
        db.Categories.Add(new Category { Id = Guid.NewGuid(), UserId = userId, Name = name, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        return 0;
    });

    private Task<int> Insert(Guid userId, Guid categoryId) => WithDb(async db =>
    {
        db.Expenses.Add(new Expense { Id = Guid.NewGuid(), UserId = userId, CategoryId = categoryId, Title = "x", Amount = 1m, ExpenseDate = new DateOnly(2026, 12, 1),
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        return 0;
    });
}
