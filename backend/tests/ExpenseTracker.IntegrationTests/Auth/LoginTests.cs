using System.Net;
using ExpenseTracker.IntegrationTests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class LoginTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private CountingPasswordHasher Hasher => Factory.Services.GetRequiredService<CountingPasswordHasher>();

    [Fact] // T-LOG-01, T-LOG-10
    public async Task Valid_login_returns_tokens_and_each_login_creates_its_own_session()
    {
        var client = NewClient();
        var user = await RegisterAsync(client);

        var first = await client.Login(user.Email, user.Password);
        var second = await client.Login(user.Email, user.Password);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var json = await ApiClient.Json(first);
        Assert.Equal(3600, json.GetProperty("expiresIn").GetInt32());
        Assert.NotNull(ApiClient.RefreshCookie(first));
        Assert.NotEqual(ApiClient.RefreshCookie(first)!.Value, ApiClient.RefreshCookie(second)!.Value);
        Assert.Equal(3, await CountSessions(user.UserId)); // registration + 2 logins
    }

    [Fact] // T-LOG-02, AUTH-BR-01
    public async Task Email_is_matched_ignoring_case_and_surrounding_spaces()
    {
        var user = await RegisterAsync(NewClient(), "Asha.Case@Example.com");
        var r = await NewClient().Login("  ASHA.CASE@EXAMPLE.COM ", user.Password);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("asha.case@example.com", (await ApiClient.Json(r)).GetProperty("user").GetProperty("email").GetString());
    }

    [Fact] // T-LOG-03, 04, 05, AUTH-AC-05
    public async Task Wrong_password_and_unknown_email_give_identical_401_and_create_no_session()
    {
        var client = NewClient();
        var user = await RegisterAsync(client);
        var sessionsBefore = await CountSessions(user.UserId);

        var wrong = await client.Login(user.Email, "Wrong123");
        var dummiesBefore = Hasher.Dummies;
        var unknown = await client.Login(UniqueEmail(), "Wrong123");

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var a = (await ApiClient.Json(wrong)).GetProperty("error"); var b = (await ApiClient.Json(unknown)).GetProperty("error");
        Assert.Equal("INVALID_CREDENTIALS", a.GetProperty("code").GetString());
        Assert.Equal(a.GetProperty("code").GetString(), b.GetProperty("code").GetString());
        Assert.Equal("Email or password is incorrect.", a.GetProperty("message").GetString());
        Assert.Equal(a.GetProperty("message").GetString(), b.GetProperty("message").GetString());
        Assert.Equal(a.EnumerateObject().Select(p => p.Name), b.EnumerateObject().Select(p => p.Name)); // same shape
        Assert.Null(ApiClient.RefreshCookie(wrong)); Assert.Null(ApiClient.RefreshCookie(unknown));
        Assert.Equal(sessionsBefore, await CountSessions(user.UserId));
        // The unknown-email path burned the same hashing cost as a real check (no timing oracle).
        Assert.Equal(dummiesBefore + 1, Hasher.Dummies);
    }

    [Fact] // T-LOG-06
    public async Task Missing_email_or_password_is_a_400_with_field_messages()
    {
        var client = NewClient();
        var r1 = await client.Post("/api/auth/login", new { password = "x" });
        var r2 = await client.Post("/api/auth/login", new { email = "a@b.com" });
        Assert.Equal(HttpStatusCode.BadRequest, r1.StatusCode);
        Assert.Equal("Email is required.", (await ApiClient.Json(r1)).GetProperty("error").GetProperty("fields")[0].GetProperty("message").GetString());
        Assert.Equal("Password is required.", (await ApiClient.Json(r2)).GetProperty("error").GetProperty("fields")[0].GetProperty("message").GetString());
    }

    [Fact] // T-LOG-07, EC-10
    public async Task Password_over_128_characters_is_a_generic_401_without_hashing()
    {
        var user = await RegisterAsync(NewClient());
        var verifies = Hasher.Verifies; var dummies = Hasher.Dummies;
        var r = await NewClient().Login(user.Email, new string('a', 500));
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        Assert.Equal("INVALID_CREDENTIALS", (await ApiClient.Json(r)).GetProperty("error").GetProperty("code").GetString());
        Assert.Equal(verifies, Hasher.Verifies); Assert.Equal(dummies, Hasher.Dummies);
    }

    [Fact] // T-LOG-12: strength rules are never revealed at login
    public async Task Weak_looking_password_is_just_a_generic_401()
    {
        var user = await RegisterAsync(NewClient());
        var r = await NewClient().Login(user.Email, "x");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        Assert.DoesNotContain("8 characters", await r.Content.ReadAsStringAsync());
    }

    [Fact] // authentication.md EC-23-ish: spaces are part of the password
    public async Task Password_with_surrounding_spaces_must_be_typed_exactly()
    {
        var user = await RegisterAsync(NewClient(), password: " abcd1234 ");
        Assert.Equal(HttpStatusCode.OK, (await NewClient().Login(user.Email, " abcd1234 ")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await NewClient().Login(user.Email, "abcd1234")).StatusCode);
    }
}

[Collection(PostgresCollection.Name)]
public class LoginThrottleTests(PostgresFixture pg) : ApiTestBase(pg)
{
    protected override IDictionary<string, string?> Settings => new Dictionary<string, string?>
    {
        ["RateLimit:LoginFailuresPerEmailAndIp"] = "3",
        ["RateLimit:LoginFailuresPerIp"] = "6",
        ["RateLimit:LoginWindowMinutes"] = "15",
    };

    [Fact] // T-LOG-08, T-LOG-09, AUTH-AC-18
    public async Task Repeated_failures_block_even_the_correct_password_until_the_window_passes()
    {
        var user = await RegisterAsync(NewClient("10.210.0.9"));
        var client = NewClient("10.210.0.1");
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.Unauthorized, (await client.Login(user.Email, "Wrong123")).StatusCode);

        var blocked = await client.Login(user.Email, user.Password);
        Assert.Equal((HttpStatusCode)429, blocked.StatusCode);
        Assert.NotNull(blocked.Headers.RetryAfter);
        Assert.Equal("RATE_LIMITED", (await ApiClient.Json(blocked)).GetProperty("error").GetProperty("code").GetString());
        Assert.Equal("Too many attempts. Try again later.", (await ApiClient.Json(blocked)).GetProperty("error").GetProperty("message").GetString());

        // Same account from another address, and another account from this address, are not blocked.
        Assert.Equal(HttpStatusCode.OK, (await NewClient("10.210.0.2").Login(user.Email, user.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Login(UniqueEmail(), "Wrong123")).StatusCode);

        Clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(5));
        Assert.Equal(HttpStatusCode.OK, (await client.Login(user.Email, user.Password)).StatusCode);
    }

    [Fact]
    public async Task One_address_trying_many_accounts_hits_the_higher_per_ip_cap()
    {
        var client = NewClient("10.211.0.1");
        for (var i = 0; i < 6; i++) await client.Login(UniqueEmail(), "Wrong123");
        Assert.Equal((HttpStatusCode)429, (await client.Login(UniqueEmail(), "Wrong123")).StatusCode);
    }
}

[Collection(PostgresCollection.Name)]
public class PasswordRehashTests(PostgresFixture pg) : ApiTestBase(pg)
{
    [Fact] // confirmed recommendation: upgrade the hash when Argon2 parameters are raised
    public async Task Login_upgrades_a_hash_made_with_weaker_parameters()
    {
        var user = await RegisterAsync(NewClient()); // m=64,t=1
        var stronger = NewFactory(settings: new Dictionary<string, string?> { ["Auth:Argon2:MemoryKiB"] = "128", ["Auth:Argon2:Iterations"] = "2" });
        Assert.Equal(HttpStatusCode.OK, (await ClientFor(stronger).Login(user.Email, user.Password)).StatusCode);

        var hash = await WithDb(db => Task.FromResult(db.Users.Single(u => u.Id == user.UserId).PasswordHash));
        Assert.Contains("m=128,t=2,p=1", hash);
        Assert.Equal(HttpStatusCode.OK, (await ClientFor(stronger).Login(user.Email, user.Password)).StatusCode);
    }
}
