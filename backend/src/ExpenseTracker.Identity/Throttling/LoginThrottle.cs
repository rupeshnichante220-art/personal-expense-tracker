using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using ExpenseTracker.Identity.Configuration;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Identity.Throttling;

/// <summary>
/// Counts failed logins only (the built-in limiter counts all requests). In-memory sliding window:
/// correct for one API instance; several instances need a shared store (technical-design.md 9.6).
/// </summary>
public interface ILoginThrottle
{
    /// <summary>Null when the attempt may proceed; otherwise how long the caller must wait.</summary>
    TimeSpan? CheckBlocked(string normalizedEmail, string ip);
    void RecordFailure(string normalizedEmail, string ip);
    /// <summary>Clears the email+IP counter. The per-IP counter is deliberately not reset (authentication.md 7.3).</summary>
    void RecordSuccess(string normalizedEmail, string ip);
    void Prune();
}

public sealed class LoginThrottle(IOptions<RateLimitOptions> options, IClock clock) : ILoginThrottle
{
    private readonly ConcurrentDictionary<string, Window> _windows = new();

    public TimeSpan? CheckBlocked(string normalizedEmail, string ip)
    {
        var o = options.Value;
        var a = RetryAfter(EmailIpKey(normalizedEmail, ip), o.LoginFailuresPerEmailAndIp);
        var b = RetryAfter(IpKey(ip), o.LoginFailuresPerIp);
        if (a is null) return b;
        if (b is null) return a;
        return a > b ? a : b;
    }

    public void RecordFailure(string normalizedEmail, string ip)
    {
        Add(EmailIpKey(normalizedEmail, ip));
        Add(IpKey(ip));
    }

    public void RecordSuccess(string normalizedEmail, string ip) => _windows.TryRemove(EmailIpKey(normalizedEmail, ip), out _);

    public void Prune()
    {
        var cutoff = clock.UtcNow - Window_();
        foreach (var (key, window) in _windows)
            if (window.PruneAndCount(cutoff) == 0) _windows.TryRemove(key, out _);
    }

    private TimeSpan Window_() => TimeSpan.FromMinutes(options.Value.LoginWindowMinutes);

    private TimeSpan? RetryAfter(string key, int limit)
    {
        if (!_windows.TryGetValue(key, out var window)) return null;
        var now = clock.UtcNow;
        var oldest = window.OldestWithin(now - Window_(), limit);
        return oldest is null ? null : oldest.Value + Window_() - now;
    }

    private void Add(string key) => _windows.GetOrAdd(key, _ => new Window()).Add(clock.UtcNow);

    // Keys are hashed so memory per entry is bounded regardless of the (attacker-chosen) email length.
    private static string EmailIpKey(string email, string ip) => "ei:" + ip + ":" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email)));
    private static string IpKey(string ip) => "ip:" + ip;

    private sealed class Window
    {
        private readonly Queue<DateTimeOffset> _failures = new();

        public void Add(DateTimeOffset at) { lock (_failures) _failures.Enqueue(at); }

        public int PruneAndCount(DateTimeOffset cutoff)
        {
            lock (_failures)
            {
                while (_failures.Count > 0 && _failures.Peek() <= cutoff) _failures.Dequeue();
                return _failures.Count;
            }
        }

        /// <summary>When at least <paramref name="limit"/> failures lie in the window, the time of the one that will expire first.</summary>
        public DateTimeOffset? OldestWithin(DateTimeOffset cutoff, int limit)
        {
            lock (_failures)
            {
                while (_failures.Count > 0 && _failures.Peek() <= cutoff) _failures.Dequeue();
                return _failures.Count >= limit ? _failures.Peek() : null;
            }
        }
    }
}
