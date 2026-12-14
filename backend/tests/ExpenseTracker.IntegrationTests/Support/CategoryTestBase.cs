using System.Net;
using System.Text.Json;
using ExpenseTracker.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.IntegrationTests.Support;

/// <summary>Helpers shared by the category tests: call the API as a user, and seed expenses straight into the database
/// (the expense endpoints belong to M3 and do not exist yet).</summary>
public abstract class CategoryTestBase(PostgresFixture pg) : ApiTestBase(pg)
{
    protected static readonly string[] Defaults = ["Bills", "Entertainment", "Food", "Healthcare", "Other", "Shopping", "Travel"];

    protected async Task<(ApiClient Client, TestUser User)> NewUser()
    {
        var client = NewClient();
        return (client, await RegisterAsync(client));
    }

    protected static async Task<JsonElement> ListOf(ApiClient c, TestUser u)
    {
        var r = await c.Get("/api/categories", u.AccessToken);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await ApiClient.Json(r)).GetProperty("items");
    }

    protected static async Task<Guid> IdOf(ApiClient c, TestUser u, string name)
    {
        var items = await ListOf(c, u);
        return items.EnumerateArray().Single(i => i.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();
    }

    protected static async Task<string> ErrorCode(HttpResponseMessage r) =>
        (await ApiClient.Json(r)).GetProperty("error").GetProperty("code").GetString()!;

    /// <summary>Response body without the per-request trace id, so two responses can be compared for identity.</summary>
    protected static async Task<string> BodyWithoutTrace(HttpResponseMessage r) =>
        System.Text.RegularExpressions.Regex.Replace(await r.Content.ReadAsStringAsync(), "\"traceId\":\"[^\"]*\"", "");

    protected static Task<HttpResponseMessage> Create(ApiClient c, TestUser u, object? body) => c.Post("/api/categories", body, u.AccessToken);
    protected static Task<HttpResponseMessage> Rename(ApiClient c, TestUser u, Guid id, object? body) => c.Send(HttpMethod.Put, $"/api/categories/{id}", body, u.AccessToken);
    protected static Task<HttpResponseMessage> Delete(ApiClient c, TestUser u, string id, string? replacement = null) =>
        c.Send(HttpMethod.Delete, $"/api/categories/{id}" + (replacement is null ? "" : $"?replacementCategoryId={replacement}"), null, u.AccessToken);
    protected static Task<HttpResponseMessage> Delete(ApiClient c, TestUser u, Guid id, Guid? replacement = null) =>
        Delete(c, u, id.ToString(), replacement?.ToString());

    protected Task SeedExpenses(Guid userId, Guid categoryId, int count, decimal amount = 10m) => WithDb(async db =>
    {
        for (var i = 0; i < count; i++)
            db.Expenses.Add(new Expense
            {
                Id = Guid.NewGuid(), UserId = userId, CategoryId = categoryId, Title = $"Item {i}", Amount = amount,
                ExpenseDate = new DateOnly(2026, 12, 1), CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            });
        await db.SaveChangesAsync();
        return 0;
    });

    protected Task<int> ExpensesIn(Guid categoryId) => WithDb(db => db.Expenses.CountAsync(e => e.CategoryId == categoryId));
    protected Task<int> TotalExpenses(Guid userId) => WithDb(db => db.Expenses.CountAsync(e => e.UserId == userId));
    protected Task<decimal> TotalSpend(Guid userId) => WithDb(async db => (await db.Expenses.Where(e => e.UserId == userId).SumAsync(e => (decimal?)e.Amount)) ?? 0m);

    protected async Task Exec(string sql)
    {
        await using var conn = new Npgsql.NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    protected Task<long> Orphans(Guid userId) => Scalar(
        "SELECT count(*) FROM expenses e LEFT JOIN categories c ON c.id=e.category_id AND c.user_id=e.user_id WHERE e.user_id=@u AND c.id IS NULL", ("u", userId));
}
