using System.Net;
using ExpenseTracker.IntegrationTests.Support;

namespace ExpenseTracker.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class EnforcementTests(PostgresFixture pg) : ApiTestBase(pg)
{
    [Theory] // T-ACC-03, AC-32, FR-02.7, FR-02.8: none of these capabilities exist
    [InlineData("PUT", "/api/users/me")]
    [InlineData("PATCH", "/api/users/me")]
    [InlineData("POST", "/api/auth/change-password")]
    [InlineData("POST", "/api/auth/forgot-password")]
    [InlineData("POST", "/api/auth/reset-password")]
    [InlineData("POST", "/api/auth/verify-email")]
    [InlineData("DELETE", "/api/users/me")]
    public async Task Profile_password_and_recovery_endpoints_do_not_exist(string method, string path)
    {
        var client = NewClient();
        var user = await RegisterAsync(client);
        foreach (var token in new string?[] { null, user.AccessToken })
        {
            var r = await client.Send(new HttpMethod(method), path, new { }, token);
            Assert.Contains(r.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
            Assert.False(string.IsNullOrEmpty((await ApiClient.Json(r)).GetProperty("error").GetProperty("code").GetString()));
        }
    }

    [Fact] // standard error shape for framework statuses
    public async Task Unknown_routes_and_wrong_methods_use_the_standard_error_body()
    {
        var client = NewClient();
        var notFound = await client.Get("/api/nothing-here");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("NOT_FOUND", (await ApiClient.Json(notFound)).GetProperty("error").GetProperty("code").GetString());

        // A known path with the wrong method falls through to the catch-all: 404 (never 200, never a leak).
        var wrongMethod = await client.Get("/api/auth/login");
        Assert.Contains(wrongMethod.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.False(string.IsNullOrEmpty((await ApiClient.Json(wrongMethod)).GetProperty("error").GetProperty("code").GetString()));
    }

    [Fact] // T-ACC-04, AUTH-AC-20, AUTH-FR-30
    public async Task A_user_id_in_the_request_body_never_replaces_the_token_identity()
    {
        var client = NewClient();
        var a = await RegisterAsync(client); var b = await RegisterAsync(client);
        var r = await client.Post("/api/_test/claim", new { userId = b.UserId }, a.AccessToken);
        var json = await ApiClient.Json(r);
        Assert.Equal(a.UserId, json.GetProperty("userId").GetGuid()); // the caller, not the claimed id
        Assert.Equal(b.UserId, json.GetProperty("requested").GetGuid());
    }

    [Fact] // deny by default
    public async Task Test_endpoints_without_AllowAnonymous_are_closed_to_anonymous_callers()
    {
        var client = NewClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Post("/api/_test/claim", new { userId = Guid.NewGuid() })).StatusCode);
    }

    [Fact] // S-09, technical-design 8.1
    public async Task Every_response_carries_security_headers_no_store_and_a_matching_trace_id()
    {
        var client = NewClient();
        var r = await client.Get("/api/_test/whoami"); // 401
        Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", r.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("frame-ancestors 'none'", r.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("no-store", r.Headers.CacheControl!.ToString());
        var traceId = (await ApiClient.Json(r)).GetProperty("error").GetProperty("traceId").GetString();
        Assert.Equal(traceId, r.Headers.GetValues("X-Correlation-Id").Single());

        var ok = await client.Login("nobody@example.com", "x");
        Assert.Contains("no-store", ok.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task A_caller_supplied_correlation_id_is_used_only_when_it_is_safe_to_log()
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/nothing");
        req.Headers.Add("X-Correlation-Id", "abc12345-good");
        var good = await NewClient().Http.SendAsync(req);
        Assert.Equal("abc12345-good", good.Headers.GetValues("X-Correlation-Id").Single());

        var req2 = new HttpRequestMessage(HttpMethod.Get, "/api/nothing");
        req2.Headers.Add("X-Correlation-Id", "bad id\"} injected");
        var bad = await NewClient().Http.SendAsync(req2);
        Assert.NotEqual("bad id\"} injected", bad.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact] // Phase 0 exit gate: a health endpoint responds
    public async Task Health_endpoints_are_anonymous_and_reveal_nothing()
    {
        var client = NewClient();
        var live = await client.Get("/health/live");
        var ready = await client.Get("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Equal("Healthy", await ready.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Readiness_is_unhealthy_when_the_database_is_unreachable()
    {
        var down = NewFactory(connection: "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=2");
        var r = await ClientFor(down).Get("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ClientFor(down).Get("/health/live")).StatusCode);
    }
}
