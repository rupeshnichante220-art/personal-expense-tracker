using System.Net;
using ExpenseTracker.IntegrationTests.Support;

namespace ExpenseTracker.IntegrationTests.Categories;

[Collection(PostgresCollection.Name)]
public class CategoryDeleteTests(PostgresFixture pg) : CategoryTestBase(pg)
{
    [Fact] // T-CAT-30
    public async Task Deleting_an_empty_category_needs_no_replacement()
    {
        var (c, u) = await NewUser();
        var id = await IdOf(c, u, "Other");
        var r = await Delete(c, u, id);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await ApiClient.Json(r);
        Assert.Equal(id, json.GetProperty("deletedCategoryId").GetGuid());
        Assert.Equal(0, json.GetProperty("reassignedExpenseCount").GetInt32());
        Assert.False(json.TryGetProperty("replacementCategoryId", out _)); // null is omitted
        Assert.Equal(6, (await ListOf(c, u)).GetArrayLength());
    }

    [Fact] // T-CAT-31, EC-11, CAT-FR-17
    public async Task A_replacement_is_ignored_when_the_category_is_empty()
    {
        var (c, u) = await NewUser();
        var id = await IdOf(c, u, "Other"); var other = await IdOf(c, u, "Food");
        await SeedExpenses(u.UserId, other, 2);
        var r = await Delete(c, u, id, other);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(0, (await ApiClient.Json(r)).GetProperty("reassignedExpenseCount").GetInt32());
        Assert.Equal(2, await ExpensesIn(other));
    }

    [Fact] // T-CAT-32, CAT-AC-06, AC-09, EC-20
    public async Task Expenses_move_to_the_replacement_and_the_total_is_unchanged()
    {
        var (c, u) = await NewUser();
        var food = await IdOf(c, u, "Food"); var bills = await IdOf(c, u, "Bills");
        await SeedExpenses(u.UserId, food, 3, 12.50m);
        await SeedExpenses(u.UserId, bills, 2, 100m);
        var spendBefore = await TotalSpend(u.UserId);

        var r = await Delete(c, u, food, bills);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await ApiClient.Json(r);
        Assert.Equal(3, json.GetProperty("reassignedExpenseCount").GetInt32());
        Assert.Equal(bills, json.GetProperty("replacementCategoryId").GetGuid());
        Assert.Equal(5, await ExpensesIn(bills));
        Assert.Equal(5, await TotalExpenses(u.UserId)); // CAT-AC-11: none lost
        Assert.Equal(spendBefore, await TotalSpend(u.UserId));
        Assert.Equal(HttpStatusCode.NotFound, (await c.Get($"/api/categories/{food}", u.AccessToken)).StatusCode);
        var item = (await ListOf(c, u)).EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == bills);
        Assert.Equal(5, item.GetProperty("expenseCount").GetInt32());
    }

    [Fact] // T-CAT-33, CAT-AC-09
    public async Task Category_with_expenses_and_no_replacement_is_409_and_unchanged()
    {
        var (c, u) = await NewUser();
        var food = await IdOf(c, u, "Food");
        await SeedExpenses(u.UserId, food, 2);
        var r = await Delete(c, u, food);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("REPLACEMENT_REQUIRED", await ErrorCode(r));
        Assert.Equal(2, await ExpensesIn(food));
        Assert.Equal(7, (await ListOf(c, u)).GetArrayLength());
    }

    [Fact] // T-CAT-34, T-CAT-35, T-CAT-36, CAT-AC-08, E-06, E-07
    public async Task Foreign_missing_malformed_and_self_replacements_all_give_the_same_400_and_change_nothing()
    {
        var (c, u) = await NewUser(); var (c2, u2) = await NewUser();
        var food = await IdOf(c, u, "Food");
        var foreign = await IdOf(c2, u2, "Food");
        await SeedExpenses(u.UserId, food, 2);

        var bodies = new List<string>();
        foreach (var replacement in new[] { foreign.ToString(), Guid.NewGuid().ToString(), food.ToString(), "not-a-guid" })
        {
            var r = await Delete(c, u, food.ToString(), replacement);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Equal("INVALID_REPLACEMENT", await ErrorCode(r));
            bodies.Add(await BodyWithoutTrace(r));
        }
        Assert.Single(bodies.Distinct());
        Assert.Equal(2, await ExpensesIn(food));
        Assert.Equal(0, await ExpensesIn(foreign));
    }

    [Fact] // T-CAT-37, CAT-AC-10, E-08, EC-12
    public async Task The_only_category_with_expenses_cannot_be_deleted()
    {
        var (c, u) = await NewUser();
        foreach (var name in Defaults.Where(n => n != "Food"))
            Assert.Equal(HttpStatusCode.OK, (await Delete(c, u, await IdOf(c, u, name))).StatusCode);
        var food = await IdOf(c, u, "Food");
        await SeedExpenses(u.UserId, food, 1);

        foreach (var replacement in new Guid?[] { null, food, Guid.NewGuid() })
        {
            var r = await Delete(c, u, food, replacement);
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            Assert.Equal("NO_REPLACEMENT_AVAILABLE", await ErrorCode(r));
        }
        Assert.Equal(1, await ExpensesIn(food));
        Assert.Equal(1, (await ListOf(c, u)).GetArrayLength());
    }

    [Fact] // T-CAT-38, EC-13
    public async Task The_last_empty_category_can_be_deleted()
    {
        var (c, u) = await NewUser();
        foreach (var name in Defaults) Assert.Equal(HttpStatusCode.OK, (await Delete(c, u, await IdOf(c, u, name))).StatusCode);
        Assert.Equal(0, (await ListOf(c, u)).GetArrayLength());
    }

    [Fact] // T-CAT-39, EC-14, CAT-FR-16: "Other" has no special status
    public async Task Other_is_deletable_with_and_without_expenses()
    {
        var (c, u) = await NewUser();
        var other = await IdOf(c, u, "Other"); var food = await IdOf(c, u, "Food");
        await SeedExpenses(u.UserId, other, 2);
        Assert.Equal(HttpStatusCode.Conflict, (await Delete(c, u, other)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Delete(c, u, other, food)).StatusCode);
        Assert.Equal(2, await ExpensesIn(food));
    }

    [Fact] // T-CAT-42, EC-07
    public async Task Deleting_twice_gives_200_then_404()
    {
        var (c, u) = await NewUser();
        var id = await IdOf(c, u, "Other");
        Assert.Equal(HttpStatusCode.OK, (await Delete(c, u, id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Delete(c, u, id)).StatusCode);
    }

    [Fact] // T-CAT-43, E-04
    public async Task Another_users_category_cannot_be_deleted()
    {
        var (c1, u1) = await NewUser(); var (c2, u2) = await NewUser();
        var theirs = await IdOf(c2, u2, "Food");
        await SeedExpenses(u2.UserId, theirs, 2);
        Assert.Equal(HttpStatusCode.NotFound, (await Delete(c1, u1, theirs)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Delete(c1, u1, theirs, await IdOf(c1, u1, "Food"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Delete(c1, u1, "not-a-guid")).StatusCode);
        Assert.Equal(2, await ExpensesIn(theirs));
        Assert.Equal(7, (await ListOf(c2, u2)).GetArrayLength());
    }

    [Fact] // T-CAT-40, CAT-AC-07, E-09: a failure after the move but before commit leaves everything as it was
    public async Task Failure_midway_rolls_back_the_move_and_the_delete()
    {
        var (c, u) = await NewUser();
        var food = await IdOf(c, u, "Food"); var bills = await IdOf(c, u, "Bills");
        await SeedExpenses(u.UserId, food, 3);

        // A trigger makes the final DELETE of the category fail, AFTER the expenses were moved in the same transaction.
        await Exec("CREATE FUNCTION fail_cat_delete() RETURNS trigger AS $$ BEGIN RAISE EXCEPTION 'injected failure'; END $$ LANGUAGE plpgsql");
        await Exec("CREATE TRIGGER trg_fail BEFORE DELETE ON categories FOR EACH ROW EXECUTE FUNCTION fail_cat_delete()");
        try
        {
            var r = await Delete(c, u, food, bills);
            Assert.Equal(HttpStatusCode.InternalServerError, r.StatusCode);
            Assert.Equal("INTERNAL_ERROR", await ErrorCode(r));
        }
        finally { await Exec("DROP TRIGGER trg_fail ON categories"); }

        Assert.Equal(3, await ExpensesIn(food));   // not moved
        Assert.Equal(0, await ExpensesIn(bills));
        Assert.Equal(7, (await ListOf(c, u)).GetArrayLength());
    }

    [Fact] // T-CAT-41, EC-15, NFR-02
    public async Task Five_thousand_expenses_move_within_the_time_target()
    {
        var (c, u) = await NewUser();
        var food = await IdOf(c, u, "Food"); var bills = await IdOf(c, u, "Bills");
        await Exec($"INSERT INTO expenses (id, user_id, category_id, title, amount, expense_date) " +
                   $"SELECT gen_random_uuid(), '{u.UserId}', '{food}', 'bulk ' || g, 1.00, DATE '2026-12-01' FROM generate_series(1, 5000) g");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = await Delete(c, u, food, bills);
        sw.Stop();
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(5000, (await ApiClient.Json(r)).GetProperty("reassignedExpenseCount").GetInt32());
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3), $"took {sw.Elapsed}");
        Assert.Equal(5000, await ExpensesIn(bills));
    }
}
