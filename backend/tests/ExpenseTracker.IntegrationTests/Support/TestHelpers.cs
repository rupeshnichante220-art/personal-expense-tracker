using System.Collections.Concurrent;
using System.Net;
using ExpenseTracker.Identity.Passwords;
using ExpenseTracker.SharedKernel.Security;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;

namespace ExpenseTracker.IntegrationTests.Support;

public sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = new(DateTimeOffset.UtcNow.UtcDateTime.AddSeconds(0), TimeSpan.Zero);
    public void Advance(TimeSpan by) => UtcNow += by;
}

/// <summary>Test-only protected endpoints (the Phase 1 exit gate asks for one).</summary>
[ApiController, Route("api/_test")]
public sealed class WhoAmITestController(ICurrentUser user) : ControllerBase
{
    public sealed record ClaimBody(Guid? UserId);

    [HttpGet("whoami")]
    public IActionResult WhoAmI() => Ok(new { userId = user.UserId, sessionId = user.SessionId });

    [HttpPost("claim")]
    public IActionResult Claim([FromBody] ClaimBody body) => Ok(new { userId = user.UserId, requested = body.UserId });
}

/// <summary>Lets a test choose the client IP per request (TestServer has none).</summary>
public sealed class TestIpStartupFilter : IStartupFilter
{
    public Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> Configure(Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> next) =>
        app =>
        {
            app.Use((ctx, nx) =>
            {
                if (ctx.Request.Headers.TryGetValue("X-Test-Ip", out var v) && IPAddress.TryParse(v.ToString(), out var ip))
                    ctx.Connection.RemoteIpAddress = ip;
                return nx();
            });
            next(app);
        };
}

public sealed class CountingPasswordHasher(Argon2PasswordHasher inner) : IPasswordHasher
{
    public int Hashes, Verifies, Dummies;
    public Task<string> HashAsync(string p, CancellationToken ct = default) { Interlocked.Increment(ref Hashes); return inner.HashAsync(p, ct); }
    public Task<bool> VerifyAsync(string p, string h, CancellationToken ct = default) { Interlocked.Increment(ref Verifies); return inner.VerifyAsync(p, h, ct); }
    public Task VerifyDummyAsync(string p, CancellationToken ct = default) { Interlocked.Increment(ref Dummies); return inner.VerifyDummyAsync(p, ct); }
    public bool NeedsRehash(string h) => inner.NeedsRehash(h);
}

public sealed class CapturingLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();
    public ConcurrentQueue<string> Entries { get; } = new();
    public string AllText => string.Join("\n", Entries);

    public ILogger CreateLogger(string categoryName) => new CaptureLogger(this, categoryName);
    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;
    public void Dispose() { }

    private sealed class CaptureLogger(CapturingLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => owner._scopes.Push(state);
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> formatter)
        {
            var parts = new List<string> { category, level.ToString(), formatter(state, ex) };
            if (state is IEnumerable<KeyValuePair<string, object?>> kv) parts.AddRange(kv.Select(p => $"{p.Key}={p.Value}"));
            owner._scopes.ForEachScope((s, l) => l.Add(s?.ToString() ?? ""), parts);
            if (ex is not null) parts.Add(ex.ToString());
            owner.Entries.Enqueue(string.Join(" | ", parts));
        }
    }
}
