using System.Net.Http.Json;
using System.Text.Json;
using ExpenseTracker.Persistence;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;

namespace ExpenseTracker.IntegrationTests.Support;

public sealed record TestUser(string Email, string Password, Guid UserId, Guid SessionId, string AccessToken, string RefreshToken);

public sealed record CookieInfo(string Name, string Value, string Raw)
{
    public bool Has(string attribute) => Raw.Split(';').Select(p => p.Trim()).Any(p => p.Equals(attribute, StringComparison.OrdinalIgnoreCase));
    public string? Attr(string name) => Raw.Split(';').Select(p => p.Trim())
        .FirstOrDefault(p => p.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))?[(name.Length + 1)..];
    public bool IsDeletion => Value == "" || (DateTimeOffset.TryParse(Attr("expires"), out var e) && e < DateTimeOffset.UtcNow.AddYears(-1));
}

public sealed class ApiClient
{
    public HttpClient Http { get; }
    public ApiClient(HttpClient http, string ip) { Http = http; Http.DefaultRequestHeaders.Add("X-Test-Ip", ip); }

    public Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, string? bearer = null,
        string? refreshCookie = null, string? origin = null)
    {
        var req = new HttpRequestMessage(method, path);
        if (body is not null) req.Content = JsonContent.Create(body);
        if (bearer is not null) req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + bearer);
        if (refreshCookie is not null) req.Headers.TryAddWithoutValidation("Cookie", "rt=" + refreshCookie);
        if (origin is not null) req.Headers.TryAddWithoutValidation("Origin", origin);
        return Http.SendAsync(req);
    }

    public Task<HttpResponseMessage> Post(string path, object? body = null, string? bearer = null, string? cookie = null, string? origin = null) =>
        Send(HttpMethod.Post, path, body, bearer, cookie, origin);
    public Task<HttpResponseMessage> Get(string path, string? bearer = null) => Send(HttpMethod.Get, path, null, bearer);
    public Task<HttpResponseMessage> Register(object body) => Post("/api/auth/register", body);
    public Task<HttpResponseMessage> Login(string email, string password) => Post("/api/auth/login", new { email, password });
    public Task<HttpResponseMessage> Refresh(string? cookie, string? origin = null) => Post("/api/auth/refresh", null, null, cookie, origin);
    public Task<HttpResponseMessage> Logout(string? bearer = null, string? cookie = null, string? origin = null) => Post("/api/auth/logout", null, bearer, cookie, origin);
    public Task<HttpResponseMessage> WhoAmI(string token) => Get("/api/_test/whoami", token);

    public static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    public static CookieInfo? RefreshCookie(HttpResponseMessage r)
    {
        if (!r.Headers.TryGetValues("Set-Cookie", out var values)) return null;
        var raw = values.FirstOrDefault(v => v.StartsWith("rt=", StringComparison.Ordinal));
        if (raw is null) return null;
        return new CookieInfo("rt", raw.Split(';')[0][3..], raw);
    }
}

/// <summary>Each test class gets its own freshly migrated database, host and clock (classes run one at a time).</summary>
public abstract class ApiTestBase(PostgresFixture postgres) : IAsyncLifetime
{
    private static int _ipCounter;
    protected FakeClock Clock { get; } = new();
    protected string ConnectionString { get; private set; } = "";
    protected ApiFactory Factory { get; private set; } = null!;
    private readonly List<ApiFactory> _extra = [];

    protected virtual IDictionary<string, string?>? Settings => null;
    protected virtual void ConfigureServices(Microsoft.Extensions.DependencyInjection.IServiceCollection services) { }

    public async Task InitializeAsync()
    {
        ConnectionString = await postgres.CreateDatabaseAsync();
        Factory = new ApiFactory(ConnectionString, Clock, Settings, ConfigureServices);
        _ = Factory.Server; // start the host now so failures surface in setup
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        foreach (var f in _extra) await f.DisposeAsync();
        NpgsqlConnection.ClearAllPools(); // idle pooled connections of finished classes must not exhaust the server
    }

    /// <summary>A second host on the same database (restart, different configuration, unreachable database...).</summary>
    protected ApiFactory NewFactory(string? connection = null, IDictionary<string, string?>? settings = null, Action<Microsoft.Extensions.DependencyInjection.IServiceCollection>? configure = null)
    {
        var f = new ApiFactory(connection ?? ConnectionString, Clock, settings, configure);
        _extra.Add(f);
        return f;
    }

    protected static ApiClient ClientFor(ApiFactory factory, string? ip = null)
    {
        var n = Interlocked.Increment(ref _ipCounter);
        var http = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        return new ApiClient(http, ip ?? $"10.{(n >> 16) & 255}.{(n >> 8) & 255}.{n & 255}");
    }

    protected ApiClient NewClient(string? ip = null) => ClientFor(Factory, ip);

    protected static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    protected static async Task<TestUser> RegisterAsync(ApiClient client, string? email = null, string password = "Passw0rd1", string name = "Asha Rao")
    {
        email ??= UniqueEmail();
        var r = await client.Register(new { fullName = name, email, password, confirmPassword = password });
        Assert.Equal(System.Net.HttpStatusCode.Created, r.StatusCode);
        return await ToUser(r, email, password);
    }

    protected static async Task<TestUser> LoginAsync(ApiClient client, string email, string password = "Passw0rd1")
    {
        var r = await client.Login(email, password);
        Assert.Equal(System.Net.HttpStatusCode.OK, r.StatusCode);
        return await ToUser(r, email, password);
    }

    private static async Task<TestUser> ToUser(HttpResponseMessage r, string email, string password)
    {
        var json = await ApiClient.Json(r);
        var token = json.GetProperty("accessToken").GetString()!;
        var jwt = new JsonWebToken(token);
        return new TestUser(email, password, Guid.Parse(jwt.GetClaim("sub").Value), Guid.Parse(jwt.GetClaim("sid").Value),
            token, ApiClient.RefreshCookie(r)!.Value);
    }

    protected async Task<T> WithDb<T>(Func<AppDbContext, Task<T>> work, ApiFactory? factory = null)
    {
        using var scope = (factory ?? Factory).Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected async Task<long> Scalar(string sql, params (string, object)[] args)
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    protected Task<long> CountUsers(string email) => Scalar("SELECT count(*) FROM users WHERE email = @e", ("e", email.Trim().ToLowerInvariant()));
    protected Task<long> CountSessions(Guid userId) => Scalar("SELECT count(*) FROM sessions WHERE user_id = @u", ("u", userId));
}
