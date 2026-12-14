using System.Net;
using ExpenseTracker.IntegrationTests.Support;

namespace ExpenseTracker.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class LogoutTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private async Task<bool> Revoked(Guid sessionId) =>
        await Scalar("SELECT count(*) FROM sessions WHERE id = @s AND revoked_at IS NOT NULL", ("s", sessionId)) == 1;

    [Fact] // T-OUT-01, T-OUT-02, T-OUT-03, AC-05, AUTH-AC-11
    public async Task Logout_revokes_the_session_clears_the_cookie_and_kills_both_tokens_immediately()
    {
        var client = NewClient();
        var user = await RegisterAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await client.WhoAmI(user.AccessToken)).StatusCode);

        Clock.Advance(TimeSpan.FromMinutes(1));
        var r = await client.Logout(bearer: user.AccessToken, cookie: user.RefreshToken);
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        var cookie = ApiClient.RefreshCookie(r)!;
        Assert.True(cookie.IsDeletion);
        Assert.Equal("/api/auth", cookie.Attr("path"));
        Assert.True(await Revoked(user.SessionId));

        Clock.Advance(TimeSpan.FromMinutes(1)); // access token is still inside its 60 minutes
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.WhoAmI(user.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Refresh(user.RefreshToken)).StatusCode);
    }

    [Fact] // T-OUT-04
    public async Task Logging_out_twice_is_204_both_times()
    {
        var client = NewClient();
        var user = await RegisterAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, (await client.Logout(cookie: user.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.Logout(cookie: user.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.Logout(bearer: user.AccessToken)).StatusCode);
    }

    [Fact] // T-OUT-05, AUTH-FR-28
    public async Task Logout_works_with_an_expired_access_token_alone()
    {
        var client = NewClient();
        var user = await RegisterAsync(client);
        Clock.Advance(TimeSpan.FromHours(3));

        Assert.Equal(HttpStatusCode.NoContent, (await client.Logout(bearer: user.AccessToken)).StatusCode);
        Assert.True(await Revoked(user.SessionId));
    }

    [Fact] // T-OUT-06
    public async Task Logout_with_no_or_garbage_credentials_is_204_and_revokes_nothing()
    {
        var client = NewClient();
        var user = await RegisterAsync(client);

        var none = await client.Logout();
        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);
        Assert.True(ApiClient.RefreshCookie(none)!.IsDeletion);
        Assert.Equal(HttpStatusCode.NoContent, (await client.Logout(bearer: "garbage.token.value", cookie: "nope")).StatusCode);
        Assert.False(await Revoked(user.SessionId));
    }

    [Fact] // T-OUT-07, AUTH-AC-13, EC-17
    public async Task Logout_ends_only_the_current_session()
    {
        var client = NewClient();
        var first = await RegisterAsync(client);
        var second = await LoginAsync(NewClient(), first.Email, first.Password);
        Assert.NotEqual(first.SessionId, second.SessionId);

        await client.Logout(bearer: first.AccessToken, cookie: first.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.WhoAmI(first.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.WhoAmI(second.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.Refresh(second.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Another_users_session_cannot_be_ended_with_my_credentials()
    {
        var a = await RegisterAsync(NewClient()); var b = await RegisterAsync(NewClient());
        await NewClient().Logout(bearer: a.AccessToken, cookie: a.RefreshToken);
        Assert.False(await Revoked(b.SessionId));
        Assert.Equal(HttpStatusCode.OK, (await NewClient().WhoAmI(b.AccessToken)).StatusCode);
    }
}
