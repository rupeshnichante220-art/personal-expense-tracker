using System.Net;
using ExpenseTracker.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.IntegrationTests.Categories;

[Collection(PostgresCollection.Name)]
public class CategoryCrudTests(PostgresFixture pg) : CategoryTestBase(pg)
{
    private static string?[] Names(System.Text.Json.JsonElement items) =>
        items.EnumerateArray().Select(i => i.GetProperty("name").GetString()).ToArray();

    [Fact] // T-CAT-12, CAT-AC-01, AC-07, AC-09b
    public async Task Registration_creates_exactly_the_seven_defaults_for_that_user_only()
    {
        var (c1, u1) = await NewUser();
        var (c2, u2) = await NewUser();
        Assert.Equal(Defaults, Names(await ListOf(c1, u1)));
        Assert.Equal(7, await Scalar("SELECT count(*) FROM categories WHERE user_id = @u", ("u", u2.UserId)));

        // Changing one user's categories does not touch the other's (AC-09b).
        Assert.Equal(HttpStatusCode.OK, (await Rename(c1, u1, await IdOf(c1, u1, "Food"), new { name = "Groceries" })).StatusCode);
        Assert.Contains("Food", Names(await ListOf(c2, u2)));
    }

    [Fact] // AUTH-FR-07 with real provisioning: a failed registration leaves no categories behind
    public async Task Failed_registration_leaves_no_categories_behind()
    {
        var before = await Scalar("SELECT count(*) FROM categories");
        var client = NewClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);
        var dup = await client.Register(new { fullName = "X", email, password = "Passw0rd1", confirmPassword = "Passw0rd1" });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Equal(before + 7, await Scalar("SELECT count(*) FROM categories")); // only the first user's seven
    }

    [Fact] // T-CAT-01
    public async Task Create_returns_201_and_appears_in_the_list_with_zero_expenses()
    {
        var (c, u) = await NewUser();
        var r = await Create(c, u, new { name = "Gym" });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var json = await ApiClient.Json(r);
        Assert.Equal("Gym", json.GetProperty("name").GetString());
        Assert.Equal(0, json.GetProperty("expenseCount").GetInt32());
        Assert.Contains("Gym", Names(await ListOf(c, u)));
    }

    [Theory] // T-CAT-02
    [InlineData(null)] [InlineData("")] [InlineData("   ")]
    public async Task Create_rejects_missing_empty_and_blank_names(string? name)
    {
        var (c, u) = await NewUser();
        var r = await Create(c, u, name is null ? new { } : new { name });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var err = (await ApiClient.Json(r)).GetProperty("error");
        Assert.Equal("VALIDATION_ERROR", err.GetProperty("code").GetString());
        Assert.Equal("Category name is required.", err.GetProperty("fields")[0].GetProperty("message").GetString());
    }

    [Fact] // T-CAT-02: no body at all
    public async Task Create_with_no_body_is_a_validation_error()
    {
        var (c, u) = await NewUser();
        Assert.Equal(HttpStatusCode.BadRequest, (await Create(c, u, null)).StatusCode);
    }

    [Theory] // T-CAT-03, CAT-AC-04
    [InlineData(1, HttpStatusCode.Created)] [InlineData(50, HttpStatusCode.Created)] [InlineData(51, HttpStatusCode.BadRequest)]
    public async Task Name_length_boundaries(int length, HttpStatusCode expected)
    {
        var (c, u) = await NewUser();
        Assert.Equal(expected, (await Create(c, u, new { name = new string('a', length) })).StatusCode);
    }

    [Fact] // CAT-BR-02: characters are counted, not UTF-16 units
    public async Task Fifty_emoji_are_accepted_and_fifty_one_rejected()
    {
        var (c, u) = await NewUser();
        Assert.Equal(HttpStatusCode.Created, (await Create(c, u, new { name = string.Concat(Enumerable.Repeat("😀", 50)) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Create(c, u, new { name = string.Concat(Enumerable.Repeat("😀", 51)) })).StatusCode);
    }

    [Fact] // T-CAT-04, CAT-AC-02, E-03
    public async Task Duplicate_names_are_rejected_ignoring_case_and_surrounding_spaces()
    {
        var (c, u) = await NewUser();
        foreach (var dup in new[] { "Food", "food", " FOOD ", "FOOD", "fOOd" })
        {
            var r = await Create(c, u, new { name = dup });
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            var err = (await ApiClient.Json(r)).GetProperty("error");
            Assert.Equal("CATEGORY_NAME_EXISTS", err.GetProperty("code").GetString());
            Assert.Equal("You already have a category with this name.", err.GetProperty("message").GetString());
            Assert.Equal("name", err.GetProperty("fields")[0].GetProperty("field").GetString());
        }
        Assert.Equal(7, (await ListOf(c, u)).GetArrayLength());
    }

    [Fact] // non-ASCII case folding (database-design I-12)
    public async Task Duplicate_check_ignores_case_for_non_ascii_letters()
    {
        var (c, u) = await NewUser();
        Assert.Equal(HttpStatusCode.Created, (await Create(c, u, new { name = "École" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Create(c, u, new { name = "école" })).StatusCode);
    }

    [Fact] // T-CAT-05, EC-01, AC-08
    public async Task Two_users_can_both_have_the_same_name()
    {
        var (c1, u1) = await NewUser(); var (c2, u2) = await NewUser();
        Assert.Equal(HttpStatusCode.Created, (await Create(c1, u1, new { name = "Pets" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Create(c2, u2, new { name = "Pets" })).StatusCode);
    }

    [Fact] // T-CAT-06, EC-16, EC-17
    public async Task Emoji_other_scripts_and_markup_are_stored_as_plain_text()
    {
        var (c, u) = await NewUser();
        foreach (var name in new[] { "🍕 Pizza", "食べ物", "<script>alert(1)</script>" })
        {
            var r = await Create(c, u, new { name });
            Assert.Equal(HttpStatusCode.Created, r.StatusCode);
            Assert.Equal(name, (await ApiClient.Json(r)).GetProperty("name").GetString());
        }
    }

    [Fact] // T-CAT-07
    public async Task Control_characters_are_rejected()
    {
        var (c, u) = await NewUser();
        foreach (var name in new[] { "Bad\u0007Name", "Line\nBreak", "Tab\tHere", "Sep\u2028x" })
            Assert.Equal(HttpStatusCode.BadRequest, (await Create(c, u, new { name })).StatusCode);
    }

    [Fact] // CAT-BR-01: inner spaces kept, outer trimmed
    public async Task Name_is_trimmed_and_inner_spaces_are_kept()
    {
        var (c, u) = await NewUser();
        var r = await Create(c, u, new { name = "  Dining   Out  " });
        Assert.Equal("Dining   Out", (await ApiClient.Json(r)).GetProperty("name").GetString());
    }

    [Fact] // T-CAT-08
    public async Task List_is_alphabetical_ignoring_case()
    {
        var (c, u) = await NewUser();
        await Create(c, u, new { name = "apple" }); await Create(c, u, new { name = "Zoo" }); await Create(c, u, new { name = "banana" });
        var names = Names(await ListOf(c, u)).Select(n => n!).ToList();
        Assert.Equal(names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), names);
        Assert.Equal("apple", names[0]);
    }

    [Fact] // T-CAT-09
    public async Task List_contains_only_own_categories()
    {
        var (c1, u1) = await NewUser(); var (c2, u2) = await NewUser();
        await Create(c2, u2, new { name = "Secret" });
        Assert.DoesNotContain("Secret", Names(await ListOf(c1, u1)));
    }

    [Fact] // T-CAT-10
    public async Task View_returns_own_category_and_404_for_unknown_or_malformed_ids()
    {
        var (c, u) = await NewUser();
        var id = await IdOf(c, u, "Food");
        var ok = await c.Get($"/api/categories/{id}", u.AccessToken);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("Food", (await ApiClient.Json(ok)).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await c.Get($"/api/categories/{Guid.NewGuid()}", u.AccessToken)).StatusCode);
        var bad = await c.Get("/api/categories/not-a-guid", u.AccessToken);
        Assert.Equal(HttpStatusCode.NotFound, bad.StatusCode);
        Assert.Equal("NOT_FOUND", await ErrorCode(bad));
    }

    [Fact] // T-CAT-11, CAT-FR-23
    public async Task Ids_user_ids_and_timestamps_in_the_body_are_ignored()
    {
        var (c, u) = await NewUser(); var (_, other) = await NewUser();
        var fakeId = Guid.NewGuid();
        var r = await Create(c, u, new { name = "Mine", id = fakeId, userId = other.UserId, createdAt = "2000-01-01T00:00:00Z", expenseCount = 99 });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var json = await ApiClient.Json(r);
        Assert.NotEqual(fakeId, json.GetProperty("id").GetGuid());
        Assert.Equal(0, json.GetProperty("expenseCount").GetInt32());
        Assert.True(json.GetProperty("createdAt").GetDateTimeOffset().Year >= 2026);
        Assert.Equal(u.UserId, await WithDb(db => db.Categories.Where(x => x.Name == "Mine").Select(x => x.UserId).SingleAsync()));
    }

    [Fact] // T-CAT-20
    public async Task Rename_changes_the_name_and_updated_at_but_not_the_id()
    {
        var (c, u) = await NewUser();
        var id = await IdOf(c, u, "Food");
        Clock.Advance(TimeSpan.FromMinutes(5));
        var r = await Rename(c, u, id, new { name = "Groceries" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await ApiClient.Json(r);
        Assert.Equal("Groceries", json.GetProperty("name").GetString());
        Assert.True(json.GetProperty("updatedAt").GetDateTimeOffset() > json.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(id, json.GetProperty("id").GetGuid()); // CAT-BR-05
    }

    [Fact] // T-CAT-20, CAT-FR-21, CAT-AC-12: expenses refer to the category, so they show the new name
    public async Task Rename_keeps_the_categorys_expenses()
    {
        var (c, u) = await NewUser();
        var id = await IdOf(c, u, "Food");
        await SeedExpenses(u.UserId, id, 3);
        var r = await Rename(c, u, id, new { name = "Groceries" });
        Assert.Equal(3, (await ApiClient.Json(r)).GetProperty("expenseCount").GetInt32());
        Assert.Equal(3, await ExpensesIn(id));
    }

    [Fact] // T-CAT-21, T-CAT-22, CAT-FR-09, EC-02
    public async Task Rename_to_a_case_variant_of_its_own_name_or_unchanged_succeeds()
    {
        var (c, u) = await NewUser();
        var id = await IdOf(c, u, "Food");
        foreach (var name in new[] { "food", "Food", "Food", " Food " })
            Assert.Equal(HttpStatusCode.OK, (await Rename(c, u, id, new { name })).StatusCode);
    }

    [Fact] // T-CAT-23, EC-03
    public async Task Rename_to_another_categorys_name_is_409_and_changes_nothing()
    {
        var (c, u) = await NewUser();
        var id = await IdOf(c, u, "Food");
        foreach (var name in new[] { "Travel", "travel", " TRAVEL " })
        {
            var r = await Rename(c, u, id, new { name });
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            Assert.Equal("CATEGORY_NAME_EXISTS", await ErrorCode(r));
        }
        Assert.Contains("Food", Names(await ListOf(c, u)));
    }

    [Fact] // T-CAT-24
    public async Task Rename_with_invalid_name_is_400()
    {
        var (c, u) = await NewUser();
        var id = await IdOf(c, u, "Food");
        Assert.Equal(HttpStatusCode.BadRequest, (await Rename(c, u, id, new { name = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Rename(c, u, id, new { name = new string('x', 51) })).StatusCode);
    }

    [Fact] // T-CAT-25, E-04, CAT-AC-14
    public async Task Another_users_category_cannot_be_viewed_or_renamed_and_looks_like_a_missing_one()
    {
        var (c1, u1) = await NewUser(); var (c2, u2) = await NewUser();
        var theirs = await IdOf(c2, u2, "Food");

        var foreignGet = await c1.Get($"/api/categories/{theirs}", u1.AccessToken);
        var missingGet = await c1.Get($"/api/categories/{Guid.NewGuid()}", u1.AccessToken);
        var foreignPut = await Rename(c1, u1, theirs, new { name = "Hacked" });
        var missingPut = await Rename(c1, u1, Guid.NewGuid(), new { name = "Hacked" });

        foreach (var r in new[] { foreignGet, missingGet, foreignPut, missingPut }) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal(await BodyWithoutTrace(foreignGet), await BodyWithoutTrace(missingGet));
        Assert.Equal(await BodyWithoutTrace(foreignPut), await BodyWithoutTrace(missingPut));
        Assert.Contains("Food", Names(await ListOf(c2, u2)));
    }

    [Fact] // T-CAT-50, E-10
    public async Task Every_endpoint_requires_a_valid_token()
    {
        var c = NewClient();
        var id = Guid.NewGuid();
        var calls = new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, "/api/categories", null), (HttpMethod.Get, $"/api/categories/{id}", null),
            (HttpMethod.Post, "/api/categories", new { name = "x" }), (HttpMethod.Put, $"/api/categories/{id}", new { name = "x" }),
            (HttpMethod.Delete, $"/api/categories/{id}", null),
        };
        foreach (var (m, p, body) in calls)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.Send(m, p, body)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.Send(m, p, body, "garbage.token.value")).StatusCode);
        }
    }

    [Fact] // CAT-AC-15, EC-13: deleting every empty category leaves a working empty state
    public async Task Zero_categories_gives_an_empty_list_and_the_app_keeps_working()
    {
        var (c, u) = await NewUser();
        foreach (var item in (await ListOf(c, u)).EnumerateArray().ToList())
            Assert.Equal(HttpStatusCode.OK, (await Delete(c, u, item.GetProperty("id").GetGuid())).StatusCode);
        Assert.Equal(0, (await ListOf(c, u)).GetArrayLength());
        Assert.Equal(HttpStatusCode.Created, (await Create(c, u, new { name = "Fresh start" })).StatusCode);
    }
}
