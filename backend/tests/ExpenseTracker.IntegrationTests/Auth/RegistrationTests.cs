using System.Net;
using ExpenseTracker.IntegrationTests.Support;
using ExpenseTracker.Persistence;
using ExpenseTracker.SharedKernel.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ExpenseTracker.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class RegistrationTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private static object Body(string email, string password = "abcd1234", string? confirm = null, string name = "Asha Rao") =>
        new { fullName = name, email, password, confirmPassword = confirm ?? password };

    [Fact] // T-REG-01, AC-01, AC-03
    public async Task Valid_registration_creates_user_session_and_logs_in()
    {
        var client = NewClient();
        var email = UniqueEmail();
        var r = await client.Register(Body(email, "Passw0rd1"));

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var text = await r.Content.ReadAsStringAsync();
        var json = System.Text.Json.JsonDocument.Parse(text).RootElement;
        Assert.Equal("Bearer", json.GetProperty("tokenType").GetString());
        Assert.Equal(3600, json.GetProperty("expiresIn").GetInt32());
        Assert.Equal(email, json.GetProperty("user").GetProperty("email").GetString());
        Assert.Equal("Asha Rao", json.GetProperty("user").GetProperty("fullName").GetString());
        var cookie = ApiClient.RefreshCookie(r)!;
        // No hash and no refresh token in the body (AC-03, AUTH-FR-19).
        Assert.DoesNotContain("argon2", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(cookie.Value, text);
        Assert.False(json.TryGetProperty("refreshToken", out _));

        Assert.Equal(1, await CountUsers(email));
        var user = await WithDb(db => Task.FromResult(db.Users.Single(u => u.Email == email)));
        Assert.StartsWith("$argon2id$", user.PasswordHash);
        Assert.NotEqual("Passw0rd1", user.PasswordHash);
        Assert.Equal(1, await CountSessions(user.Id));
    }

    [Fact] // T-REG-16
    public async Task Same_password_for_two_users_gives_different_stored_hashes()
    {
        var a = await RegisterAsync(NewClient()); var b = await RegisterAsync(NewClient());
        var hashes = await WithDb(db => Task.FromResult(db.Users.Where(u => u.Id == a.UserId || u.Id == b.UserId).Select(u => u.PasswordHash).ToList()));
        Assert.Equal(2, hashes.Distinct().Count());
    }

    [Fact] // T-REG-03
    public async Task Empty_object_and_empty_body_list_all_four_fields()
    {
        var client = NewClient();
        foreach (var r in new[] { await client.Post("/api/auth/register", new { }), await client.Post("/api/auth/register") })
        {
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            var err = (await ApiClient.Json(r)).GetProperty("error");
            Assert.Equal("VALIDATION_ERROR", err.GetProperty("code").GetString());
            var fields = err.GetProperty("fields").EnumerateArray().Select(f => f.GetProperty("field").GetString()).Order().ToArray();
            Assert.Equal(new[] { "confirmPassword", "email", "fullName", "password" }, fields);
            Assert.False(string.IsNullOrEmpty(err.GetProperty("traceId").GetString()));
        }
    }

    [Theory] // T-REG-04, T-REG-09
    [InlineData("abc")] [InlineData("a@b")] [InlineData("@b.com")] [InlineData("a b@c.com")]
    public async Task Invalid_email_is_rejected_and_nothing_is_created(string email)
    {
        var r = await NewClient().Register(Body(email));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(0, await Scalar("SELECT count(*) FROM users WHERE email = @e", ("e", email)));
    }

    [Fact]
    public async Task Mismatch_and_weak_password_and_bad_email_are_all_reported_in_one_response()
    {
        var r = await NewClient().Register(Body("nope", "abc", "xyz"));
        var fields = (await ApiClient.Json(r)).GetProperty("error").GetProperty("fields").EnumerateArray()
            .Select(f => f.GetProperty("field").GetString()).Order().ToArray();
        Assert.Equal(new[] { "confirmPassword", "email", "password" }, fields);
    }

    [Theory] // T-REG-07: 7 rejected, 8 and 128 accepted, 129 rejected
    [InlineData(7, false)] [InlineData(8, true)] [InlineData(128, true)] [InlineData(129, false)]
    public async Task Password_length_boundaries(int length, bool accepted)
    {
        var pw = new string('a', length - 1) + "1";
        var email = UniqueEmail();
        var r = await NewClient().Register(Body(email, pw));
        Assert.Equal(accepted ? HttpStatusCode.Created : HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(accepted ? 1 : 0, await CountUsers(email));
    }

    [Theory] // T-REG-08
    [InlineData("abcdefgh", false)] [InlineData("12345678", false)] [InlineData("abcd1234", true)] [InlineData("ab cd 123!", true)]
    public async Task Password_composition(string pw, bool accepted)
    {
        var r = await NewClient().Register(Body(UniqueEmail(), pw));
        Assert.Equal(accepted ? HttpStatusCode.Created : HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact] // T-REG-11 plus DB column sizes
    public async Task Name_and_email_at_their_maximum_lengths_are_stored()
    {
        var name = new string('n', 100);
        var email = new string('a', 64) + "@" + new string('d', 254 - 64 - 1 - 4) + ".com";
        Assert.Equal(254, email.Length);
        var r = await NewClient().Register(Body(email, name: name));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal(1, await CountUsers(email));
    }

    [Fact] // T-REG-05, T-REG-06, T-REG-15, AUTH-AC-03
    public async Task Duplicate_email_is_409_in_any_case_and_with_spaces_and_creates_nothing()
    {
        var client = NewClient();
        var email = UniqueEmail();
        Assert.Equal(HttpStatusCode.Created, (await client.Register(Body(email))).StatusCode);

        foreach (var variant in new[] { email, email.ToUpperInvariant(), "  " + email.ToUpperInvariant() + " " })
        {
            var r = await client.Register(Body(variant));
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            var err = (await ApiClient.Json(r)).GetProperty("error");
            Assert.Equal("EMAIL_ALREADY_REGISTERED", err.GetProperty("code").GetString());
            Assert.Equal("This email is already registered.", err.GetProperty("message").GetString());
        }
        Assert.Equal(1, await CountUsers(email));
    }

    [Fact] // T-REG-14, AUTH-AC-04, EC-02
    public async Task Simultaneous_registrations_of_one_email_produce_exactly_one_account()
    {
        var email = UniqueEmail();
        var statuses = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
            (await NewClient().Register(Body(email))).StatusCode));

        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(7, statuses.Count(s => s == HttpStatusCode.Conflict)); // never a 500
        Assert.Equal(1, await CountUsers(email));
    }

    [Fact] // T-REG-17
    public async Task Malformed_json_wrong_types_and_wrong_content_type_are_rejected_in_the_standard_shape()
    {
        var http = NewClient().Http;
        var bad = await http.PostAsync("/api/auth/register", new StringContent("{not json", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("BAD_REQUEST", (await ApiClient.Json(bad)).GetProperty("error").GetProperty("code").GetString());

        var wrongType = await NewClient().Post("/api/auth/register", new { fullName = "A", email = UniqueEmail(), password = 12345678, confirmPassword = 12345678 });
        Assert.Equal(HttpStatusCode.BadRequest, wrongType.StatusCode);
        Assert.Equal("BAD_REQUEST", (await ApiClient.Json(wrongType)).GetProperty("error").GetProperty("code").GetString());

        var text = await http.PostAsync("/api/auth/register", new StringContent("hello", System.Text.Encoding.UTF8, "text/plain"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, text.StatusCode);
        Assert.Equal("UNSUPPORTED_MEDIA_TYPE", (await ApiClient.Json(text)).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact] // EC-09
    public async Task Oversized_body_is_rejected_before_parsing()
    {
        var r = await NewClient().Register(new { fullName = new string('x', 20_000), email = "a@b.com", password = "abcd1234", confirmPassword = "abcd1234" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact] // T-REG-18, EC-08
    public async Task Markup_in_name_is_stored_as_plain_data()
    {
        const string name = "<script>alert(1)</script>";
        var email = "x';DROP-TABLE-users--" + Guid.NewGuid().ToString("N") + "@example.com";
        var r = await NewClient().Register(Body(email, name: name));
        // The email with SQL text is a syntactically valid address, so it is just data too.
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal(name, (await ApiClient.Json(r)).GetProperty("user").GetProperty("fullName").GetString());
        Assert.True(await Scalar("SELECT count(*) FROM users") >= 1);
    }

    [Fact] // T-REG-13, AUTH-AC-01: the user row is already written inside the transaction when provisioning fails
    public async Task Failure_in_default_category_step_rolls_back_everything_and_the_email_stays_free()
    {
        var email = UniqueEmail();
        var failing = NewFactory(configure: s =>
        {
            s.RemoveAll<ICategoryProvisioning>();
            s.AddScoped<ICategoryProvisioning, FailingProvisioning>();
        });
        var failingClient = ClientFor(failing);

        var r = await failingClient.Register(Body(email));
        Assert.Equal(HttpStatusCode.InternalServerError, r.StatusCode);
        var err = (await ApiClient.Json(r)).GetProperty("error");
        Assert.Equal("INTERNAL_ERROR", err.GetProperty("code").GetString());
        Assert.Equal("Something went wrong. Please try again.", err.GetProperty("message").GetString());
        Assert.DoesNotContain("injected", await r.Content.ReadAsStringAsync()); // no internal detail leaks
        Assert.Null(ApiClient.RefreshCookie(r));

        Assert.Equal(0, await CountUsers(email));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM sessions s JOIN users u ON u.id = s.user_id WHERE u.email = @e", ("e", email)));
        // The same email can be registered afterwards.
        Assert.Equal(HttpStatusCode.Created, (await NewClient().Register(Body(email))).StatusCode);
    }

    private sealed class FailingProvisioning(AppDbContext db) : ICategoryProvisioning
    {
        public async Task ProvisionDefaultCategoriesAsync(Guid userId, CancellationToken ct)
        {
            await db.SaveChangesAsync(ct); // writes the user row inside the open transaction...
            throw new InvalidOperationException("injected failure"); // ...then fails
        }
    }

    [Fact] // T-NFR-03: unreachable database
    public async Task Database_outage_during_registration_is_503_and_creates_nothing()
    {
        var down = NewFactory(connection: "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=2;Command Timeout=2");
        var r = await ClientFor(down).Register(Body(UniqueEmail()));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Equal("SERVICE_UNAVAILABLE", (await ApiClient.Json(r)).GetProperty("error").GetProperty("code").GetString());
    }
}

[Collection(PostgresCollection.Name)]
public class RegistrationRateLimitTests(PostgresFixture pg) : ApiTestBase(pg)
{
    protected override IDictionary<string, string?> Settings => new Dictionary<string, string?> { ["RateLimit:RegisterPerIpPerHour"] = "5" };

    [Fact] // T-REG-21
    public async Task Sixth_registration_from_one_ip_in_an_hour_is_429()
    {
        var client = NewClient("10.200.0.1");
        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.Created, (await RegisterRaw(client)).StatusCode);

        var email = UniqueEmail();
        var r = await client.Register(new { fullName = "A", email, password = "abcd1234", confirmPassword = "abcd1234" });
        Assert.Equal((HttpStatusCode)429, r.StatusCode);
        Assert.True(r.Headers.RetryAfter is not null);
        Assert.Equal("RATE_LIMITED", (await ApiClient.Json(r)).GetProperty("error").GetProperty("code").GetString());
        Assert.Equal(0, await CountUsers(email));

        // Another address is unaffected.
        Assert.Equal(HttpStatusCode.Created, (await RegisterRaw(NewClient("10.200.0.2"))).StatusCode);
    }

    private static Task<HttpResponseMessage> RegisterRaw(ApiClient c) =>
        c.Register(new { fullName = "A", email = UniqueEmail(), password = "abcd1234", confirmPassword = "abcd1234" });
}
