using System.Net;
using ExpenseTracker.Identity.Sessions;
using ExpenseTracker.IntegrationTests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class SessionCleanupTests(PostgresFixture pg) : ApiTestBase(pg)
{
    [Fact] // technical-design 5.5: remove sessions expired or revoked more than 7 days ago
    public async Task Cleanup_removes_only_sessions_dead_for_more_than_seven_days()
    {
        var client = NewClient();
        var active = await RegisterAsync(client);
        var revokedLong = await RegisterAsync(client);
        var revokedRecent = await RegisterAsync(client);
        var expiredLong = await RegisterAsync(client);

        await client.Logout(cookie: revokedLong.RefreshToken);
        Clock.Advance(TimeSpan.FromDays(8)); // revokedLong is now revoked 8 days ago; expiredLong's 7-day window ended 1 day ago
        await client.Logout(cookie: revokedRecent.RefreshToken); // revoked "now"
        var keep = await LoginAsync(client, active.Email); // a fresh session today

        var removed = await WithDb(async db =>
        {
            using var scope = Factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<SessionCleanup>().RunAsync();
        });

        // active(7d window ended 1 day ago -> still within the 7-day retention), expiredLong likewise: only the long-revoked one goes.
        Assert.Equal(1, removed);
        Assert.Equal(0, await CountSessions(revokedLong.UserId));
        Assert.Equal(1, await CountSessions(revokedRecent.UserId));
        Assert.Equal(2, await CountSessions(active.UserId));
        Assert.Equal(1, await CountSessions(expiredLong.UserId));
        Assert.Equal(HttpStatusCode.OK, (await client.WhoAmI(keep.AccessToken)).StatusCode);

        Clock.Advance(TimeSpan.FromDays(2)); // the never-refreshed sessions have now been expired for 3 days... still kept
        Clock.Advance(TimeSpan.FromDays(6)); // ...and now more than 7 days
        var removed2 = await WithDb(async db =>
        {
            using var scope = Factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<SessionCleanup>().RunAsync();
        });
        Assert.True(removed2 >= 3);
        Assert.Equal(0, await CountSessions(expiredLong.UserId));
    }
}

[Collection(PostgresCollection.Name)]
public class SensitiveDataLoggingTests(PostgresFixture pg) : ApiTestBase(pg)
{
    [Fact] // AUTH-AC-21, T-NFR-01
    public async Task Logs_never_contain_passwords_tokens_hashes_or_emails()
    {
        const string password = "S3cretPassw0rd!xyz";
        var client = NewClient();
        var email = $"private-{Guid.NewGuid():N}@example.com";

        var user = await RegisterAsync(client, email, password, "Private Person");
        await client.Register(new { fullName = "Dup", email, password, confirmPassword = password }); // duplicate
        await client.Login(email, "WrongPassw0rd"); // failure
        await client.Login("ghost-" + email, password); // unknown email
        var login = await LoginAsync(client, email, password);
        var refreshed = await client.Refresh(login.RefreshToken);
        var newCookie = ApiClient.RefreshCookie(refreshed)!.Value;
        Clock.Advance(TimeSpan.FromSeconds(30));
        await client.Refresh(login.RefreshToken); // reuse -> revoked
        await client.WhoAmI(user.AccessToken);
        await client.Logout(bearer: user.AccessToken, cookie: user.RefreshToken);
        var hash = await WithDb(db => Task.FromResult(db.Users.Single(u => u.Id == user.UserId).PasswordHash));

        var logs = Factory.Logs.AllText;
        Assert.NotEmpty(logs);
        foreach (var secret in new[] { password, "WrongPassw0rd", email, "Private Person", user.AccessToken, user.RefreshToken,
                                       login.AccessToken, login.RefreshToken, newCookie, hash, "$argon2" })
            Assert.DoesNotContain(secret, logs, StringComparison.OrdinalIgnoreCase);
        // The useful events are there, identified by ids only.
        Assert.Contains("User registered", logs);
        Assert.Contains("Login failed", logs);
        Assert.Contains("Logout", logs);
    }
}
