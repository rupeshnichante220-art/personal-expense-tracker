using System.Net;
using System.Text;
using ExpenseTracker.Identity.Tokens;
using ExpenseTracker.IntegrationTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace ExpenseTracker.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class TokenTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private async Task<TestUser> NewUser() => await RegisterAsync(NewClient());

    private static async Task AssertUnauthenticated(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        var err = (await ApiClient.Json(r)).GetProperty("error");
        Assert.Equal("UNAUTHENTICATED", err.GetProperty("code").GetString());
        Assert.Equal("Please log in to continue.", err.GetProperty("message").GetString());
    }

    // ---- access token -------------------------------------------------------------------

    [Fact] // T-TOK-01 + Phase 1 exit gate: identity comes only from the token
    public async Task Valid_token_reaches_a_protected_endpoint_as_exactly_that_user()
    {
        var user = await NewUser();
        var r = await NewClient().WhoAmI(user.AccessToken);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await ApiClient.Json(r);
        Assert.Equal(user.UserId, json.GetProperty("userId").GetGuid());
        Assert.Equal(user.SessionId, json.GetProperty("sessionId").GetGuid());
    }

    [Fact] // T-TOK-02, AC-06
    public async Task Missing_authorization_header_is_401_in_the_standard_shape()
    {
        var r = await NewClient().Get("/api/_test/whoami");
        await AssertUnauthenticated(r);
        Assert.False(string.IsNullOrEmpty((await ApiClient.Json(r)).GetProperty("error").GetProperty("traceId").GetString()));
    }

    [Fact] // T-TOK-03, AC-31
    public async Task Malformed_tampered_unsigned_and_wrong_key_tokens_are_all_401()
    {
        var user = await NewUser();
        var client = NewClient();
        var parts = user.AccessToken.Split('.');
        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1])).Replace(user.UserId.ToString(), Guid.NewGuid().ToString());
        var tampered = $"{parts[0]}.{Base64UrlEncoder.Encode(payload)}.{parts[2]}";
        var none = $"{Base64UrlEncoder.Encode("{\"alg\":\"none\"}")}.{parts[1]}.";
        var wrongKey = new TokenService(
            Microsoft.Extensions.Options.Options.Create(new ExpenseTracker.Identity.Configuration.JwtOptions { SigningKey = "another-key-another-key-another-key-123456" }),
            Microsoft.Extensions.Options.Options.Create(new ExpenseTracker.Identity.Configuration.AuthOptions()), Clock)
            .CreateAccessToken(user.UserId, user.SessionId).Value;

        foreach (var token in new[] { "abc.def.ghi", "garbage", tampered, none, wrongKey })
            await AssertUnauthenticated(await client.WhoAmI(token));
        // Wrong scheme
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/_test/whoami");
        req.Headers.TryAddWithoutValidation("Authorization", "Basic " + user.AccessToken);
        await AssertUnauthenticated(await client.Http.SendAsync(req));
    }

    [Fact] // T-TOK-04, T-TOK-05, AUTH-AC-06
    public async Task Token_works_at_59_minutes_and_is_rejected_at_61_minutes_without_refresh()
    {
        var user = await NewUser();
        var client = NewClient();
        Clock.Advance(TimeSpan.FromMinutes(59));
        Assert.Equal(HttpStatusCode.OK, (await client.WhoAmI(user.AccessToken)).StatusCode);
        Clock.Advance(TimeSpan.FromMinutes(2));
        await AssertUnauthenticated(await client.WhoAmI(user.AccessToken));
    }

    [Fact] // T-TOK-07
    public async Task Correctly_signed_token_for_an_unknown_session_or_user_is_401()
    {
        var user = await NewUser();
        var tokens = Factory.Services.GetRequiredService<ITokenService>();
        var client = NewClient();
        await AssertUnauthenticated(await client.WhoAmI(tokens.CreateAccessToken(Guid.NewGuid(), Guid.NewGuid()).Value));
        // Real session id but a different user id.
        await AssertUnauthenticated(await client.WhoAmI(tokens.CreateAccessToken(Guid.NewGuid(), user.SessionId).Value));
    }

    // ---- refresh ------------------------------------------------------------------------

    [Fact] // T-TOK-08, AUTH-AC-08, AUTH-AC-07
    public async Task Refresh_rotates_the_token_and_returns_a_working_access_token()
    {
        var user = await NewUser();
        var client = NewClient();
        Clock.Advance(TimeSpan.FromMinutes(61)); // access token expired

        var r = await client.Refresh(user.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await ApiClient.Json(r);
        var newAccess = json.GetProperty("accessToken").GetString()!;
        var newCookie = ApiClient.RefreshCookie(r)!;
        Assert.NotEqual(user.RefreshToken, newCookie.Value);
        Assert.Equal(user.UserId, json.GetProperty("user").GetProperty("id").GetGuid());
        Assert.Equal(3600, json.GetProperty("expiresIn").GetInt32());
        Assert.False(json.TryGetProperty("refreshToken", out _));
        Assert.Equal(HttpStatusCode.OK, (await client.WhoAmI(newAccess)).StatusCode);
        // Same session id: rotation, not a new login.
        Assert.Equal(user.SessionId, (await ApiClient.Json(await client.WhoAmI(newAccess))).GetProperty("sessionId").GetGuid());
    }

    [Fact] // T-TOK-09, T-TOK-10
    public async Task Missing_unknown_or_altered_cookie_is_401_and_clears_the_cookie()
    {
        var user = await NewUser();
        var client = NewClient();
        foreach (var cookie in new string?[] { null, "", "random", user.RefreshToken + "x", new string('a', 500) })
        {
            var r = await client.Refresh(cookie);
            await AssertUnauthenticated(r);
            Assert.True(ApiClient.RefreshCookie(r)!.IsDeletion);
        }
        // The real token still works: bad attempts did not hurt the session.
        Assert.Equal(HttpStatusCode.OK, (await client.Refresh(user.RefreshToken)).StatusCode);
    }

    [Fact] // T-TOK-11, AUTH-FR-22, EC-15
    public async Task Reusing_a_rotated_token_after_the_grace_window_revokes_the_whole_session()
    {
        var user = await NewUser();
        var client = NewClient();
        var rotated = ApiClient.RefreshCookie(await client.Refresh(user.RefreshToken))!.Value; // C1 -> C2

        Clock.Advance(TimeSpan.FromSeconds(11));
        var reuse = await client.Refresh(user.RefreshToken); // stale C1
        await AssertUnauthenticated(reuse);
        Assert.True(ApiClient.RefreshCookie(reuse)!.IsDeletion);

        await AssertUnauthenticated(await client.Refresh(rotated)); // the legitimate newest token dies too
        await AssertUnauthenticated(await client.WhoAmI(user.AccessToken)); // and so do access tokens of that session
        Assert.Contains("reuse detected", Factory.Logs.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact] // T-TOK-12, EC-14
    public async Task Reuse_inside_the_grace_window_is_a_benign_409_and_keeps_the_session_alive()
    {
        var user = await NewUser();
        var client = NewClient();
        var newCookie = ApiClient.RefreshCookie(await client.Refresh(user.RefreshToken))!.Value;

        Clock.Advance(TimeSpan.FromSeconds(5));
        var race = await client.Refresh(user.RefreshToken);
        Assert.Equal(HttpStatusCode.Conflict, race.StatusCode);
        Assert.Equal("REFRESH_IN_PROGRESS", (await ApiClient.Json(race)).GetProperty("error").GetProperty("code").GetString());
        Assert.Null(ApiClient.RefreshCookie(race)); // must NOT clear the cookie the winner just set

        Assert.Equal(HttpStatusCode.OK, (await client.Refresh(newCookie)).StatusCode); // retry with the new cookie works
    }

    [Fact] // T-TOK-13
    public async Task Two_simultaneous_refreshes_with_one_cookie_yield_one_success_and_one_benign_conflict()
    {
        var user = await NewUser();
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => NewClient().Refresh(user.RefreshToken)));

        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        var winner = ApiClient.RefreshCookie(results.Single(r => r.StatusCode == HttpStatusCode.OK))!.Value;
        Assert.Equal(HttpStatusCode.OK, (await NewClient().Refresh(winner)).StatusCode); // session intact
    }

    [Fact] // T-TOK-14, AUTH-AC-15
    public async Task Session_idle_for_seven_days_cannot_be_refreshed()
    {
        var user = await NewUser();
        Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));
        await AssertUnauthenticated(await NewClient().Refresh(user.RefreshToken));
    }

    [Fact] // T-TOK-16: sliding window moves with use
    public async Task Refreshing_before_seven_days_extends_the_session()
    {
        var user = await NewUser();
        var client = NewClient();
        Clock.Advance(TimeSpan.FromDays(6));
        var c2 = ApiClient.RefreshCookie(await client.Refresh(user.RefreshToken))!.Value;
        Clock.Advance(TimeSpan.FromDays(6)); // day 12: beyond the first 7 days, within the extended window
        Assert.Equal(HttpStatusCode.OK, (await client.Refresh(c2)).StatusCode);
    }

    [Fact] // T-TOK-15: absolute 30-day cap even when used daily
    public async Task Daily_use_cannot_keep_a_session_alive_past_30_days()
    {
        var user = await NewUser();
        var client = NewClient();
        var cookie = user.RefreshToken;
        for (var day = 1; day <= 29; day++)
        {
            Clock.Advance(TimeSpan.FromDays(1));
            var r = await client.Refresh(cookie);
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            cookie = ApiClient.RefreshCookie(r)!.Value;
        }
        Clock.Advance(TimeSpan.FromDays(1) + TimeSpan.FromSeconds(1));
        await AssertUnauthenticated(await client.Refresh(cookie));
    }

    [Fact] // T-TOK-17, AUTH-AC-09
    public async Task Refresh_cookie_has_the_required_security_attributes()
    {
        var client = NewClient();
        var email = UniqueEmail();
        var r = await client.Register(new { fullName = "A", email, password = "abcd1234", confirmPassword = "abcd1234" });
        var cookie = ApiClient.RefreshCookie(r)!;

        Assert.True(cookie.Has("httponly")); Assert.True(cookie.Has("secure"));
        Assert.Equal("strict", cookie.Attr("samesite")!.ToLowerInvariant());
        Assert.Equal("/api/auth", cookie.Attr("path"));
        Assert.Null(cookie.Attr("domain"));
        var maxAge = int.Parse(cookie.Attr("max-age")!);
        Assert.InRange(maxAge, 7 * 86400 - 5, 7 * 86400); // sliding lifetime, never beyond the absolute limit

        // Near the end of the absolute window the cookie lifetime shrinks to what is left.
        var cookieValue = cookie.Value;
        for (var d = 0; d < 28; d++) { Clock.Advance(TimeSpan.FromDays(1)); cookieValue = ApiClient.RefreshCookie(await client.Refresh(cookieValue))!.Value; }
        var last = await client.Refresh(cookieValue);
        Assert.InRange(int.Parse(ApiClient.RefreshCookie(last)!.Attr("max-age")!), 1, 2 * 86400);
    }

    [Fact] // T-TOK-18, AUTH-AC-10
    public async Task Only_a_sha256_hash_of_the_refresh_token_is_stored()
    {
        var user = await NewUser();
        var row = await WithDb(db => Task.FromResult(db.Sessions.Single(s => s.Id == user.SessionId)));
        Assert.Equal(32, row.RefreshTokenHash.Length);
        Assert.Equal(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(user.RefreshToken)), row.RefreshTokenHash);
        Assert.DoesNotContain(user.RefreshToken, Convert.ToBase64String(row.RefreshTokenHash));
        Assert.Equal(Clock.UtcNow.AddDays(30).ToUnixTimeSeconds(), row.AbsoluteExpiresAt.ToUnixTimeSeconds());
        Assert.Equal(Clock.UtcNow.AddDays(7).ToUnixTimeSeconds(), row.ExpiresAt.ToUnixTimeSeconds());
    }

    [Fact] // T-TOK-23, S-10
    public async Task Cross_site_origin_is_refused_for_refresh_and_logout_without_touching_the_session()
    {
        var user = await NewUser();
        var client = NewClient();

        var refresh = await client.Refresh(user.RefreshToken, origin: "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, refresh.StatusCode);
        Assert.Equal("FORBIDDEN", (await ApiClient.Json(refresh)).GetProperty("error").GetProperty("code").GetString());
        var logout = await client.Logout(cookie: user.RefreshToken, origin: "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, logout.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.WhoAmI(user.AccessToken)).StatusCode); // still signed in
        Assert.Equal(HttpStatusCode.OK, (await client.Refresh(user.RefreshToken, origin: "http://localhost")).StatusCode); // same origin passes
    }

    [Fact]
    public async Task Refresh_is_rate_limited_per_session_cookie()
    {
        var limited = NewFactory(settings: new Dictionary<string, string?> { ["RateLimit:RefreshPerMinute"] = "3" });
        var client = ClientFor(limited, "10.220.0.1");
        for (var i = 0; i < 3; i++) await client.Refresh("some-cookie");
        var r = await client.Refresh("some-cookie");
        Assert.Equal((HttpStatusCode)429, r.StatusCode);
        Assert.NotNull(r.Headers.RetryAfter);
    }

    // ---- availability and restart -------------------------------------------------------

    [Fact] // T-NFR-02
    public async Task Sessions_survive_a_server_restart()
    {
        var user = await NewUser();
        var restarted = NewFactory(); // a brand-new host process on the same database
        var client = ClientFor(restarted);

        Assert.Equal(HttpStatusCode.OK, (await client.WhoAmI(user.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.Refresh(user.RefreshToken)).StatusCode);
    }

    [Fact] // T-TOK-19, E-20: a database outage is a 503, never a logout
    public async Task Database_outage_during_refresh_or_a_protected_call_is_503_and_the_session_is_untouched()
    {
        var user = await NewUser();
        var down = NewFactory(connection: "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=2;Command Timeout=2");
        var client = ClientFor(down);

        var refresh = await client.Refresh(user.RefreshToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refresh.StatusCode);
        Assert.Null(ApiClient.RefreshCookie(refresh)); // cookie is NOT cleared
        var protectedCall = await client.WhoAmI(user.AccessToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, protectedCall.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await NewClient().Refresh(user.RefreshToken)).StatusCode); // database back: still valid
    }
}
