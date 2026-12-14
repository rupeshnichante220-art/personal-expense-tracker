using ExpenseTracker.Identity.Configuration;
using ExpenseTracker.Identity.Throttling;
using ExpenseTracker.UnitTests.Support;

namespace ExpenseTracker.UnitTests.Identity;

public class LoginThrottleTests
{
    private readonly FakeClock _clock = new();

    private LoginThrottle Create(int perEmailIp = 10, int perIp = 50, int windowMinutes = 15) =>
        new(TestOptions.Of(new RateLimitOptions
        {
            LoginFailuresPerEmailAndIp = perEmailIp,
            LoginFailuresPerIp = perIp,
            LoginWindowMinutes = windowMinutes,
        }), _clock);

    [Fact]
    public void Tenth_failure_blocks_so_the_eleventh_attempt_is_refused()
    {
        var throttle = Create();
        for (var i = 0; i < 9; i++) throttle.RecordFailure("a@x.com", "1.1.1.1");
        Assert.Null(throttle.CheckBlocked("a@x.com", "1.1.1.1"));

        throttle.RecordFailure("a@x.com", "1.1.1.1");
        Assert.NotNull(throttle.CheckBlocked("a@x.com", "1.1.1.1"));
    }

    [Fact]
    public void Retry_after_is_the_time_until_the_oldest_failure_leaves_the_window()
    {
        var throttle = Create(perEmailIp: 2);
        throttle.RecordFailure("a@x.com", "1.1.1.1");
        _clock.Advance(TimeSpan.FromMinutes(5));
        throttle.RecordFailure("a@x.com", "1.1.1.1");

        Assert.Equal(TimeSpan.FromMinutes(10), throttle.CheckBlocked("a@x.com", "1.1.1.1"));
    }

    [Fact]
    public void Block_ends_after_the_window()
    {
        var throttle = Create(perEmailIp: 3);
        for (var i = 0; i < 3; i++) throttle.RecordFailure("a@x.com", "1.1.1.1");
        Assert.NotNull(throttle.CheckBlocked("a@x.com", "1.1.1.1"));

        _clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));
        Assert.Null(throttle.CheckBlocked("a@x.com", "1.1.1.1"));
    }

    [Fact]
    public void Failures_are_counted_per_email_and_ip_so_other_accounts_and_addresses_are_unaffected()
    {
        var throttle = Create(perEmailIp: 3);
        for (var i = 0; i < 3; i++) throttle.RecordFailure("a@x.com", "1.1.1.1");

        Assert.NotNull(throttle.CheckBlocked("a@x.com", "1.1.1.1"));
        Assert.Null(throttle.CheckBlocked("b@x.com", "1.1.1.1"));
        Assert.Null(throttle.CheckBlocked("a@x.com", "2.2.2.2"));
    }

    [Fact]
    public void Higher_per_ip_cap_blocks_an_address_that_sprays_many_emails()
    {
        var throttle = Create(perEmailIp: 10, perIp: 5);
        for (var i = 0; i < 5; i++) throttle.RecordFailure($"user{i}@x.com", "1.1.1.1");

        Assert.NotNull(throttle.CheckBlocked("brand-new@x.com", "1.1.1.1"));
        Assert.Null(throttle.CheckBlocked("brand-new@x.com", "2.2.2.2"));
    }

    [Fact]
    public void Success_clears_the_email_and_ip_counter_but_not_the_per_ip_counter()
    {
        var throttle = Create(perEmailIp: 5, perIp: 4);
        for (var i = 0; i < 3; i++) throttle.RecordFailure("a@x.com", "1.1.1.1");
        throttle.RecordSuccess("a@x.com", "1.1.1.1");

        // email+IP counter is back to zero: 4 more failures are still allowed for it...
        throttle.RecordFailure("a@x.com", "1.1.1.1");
        // ...but the per-IP counter kept all 4 failures and now blocks the address.
        Assert.NotNull(throttle.CheckBlocked("a@x.com", "1.1.1.1"));
    }

    [Fact]
    public void Prune_removes_expired_entries()
    {
        var throttle = Create(perEmailIp: 1);
        throttle.RecordFailure("a@x.com", "1.1.1.1");
        _clock.Advance(TimeSpan.FromMinutes(20));
        throttle.Prune();
        Assert.Null(throttle.CheckBlocked("a@x.com", "1.1.1.1"));
    }

    [Fact]
    public async Task Concurrent_failures_are_all_counted()
    {
        var throttle = Create(perEmailIp: 1000, perIp: 1000);
        await Task.WhenAll(Enumerable.Range(0, 500).Select(_ => Task.Run(() => throttle.RecordFailure("a@x.com", "1.1.1.1"))));

        var strict = Create(perEmailIp: 500, perIp: 500);
        await Task.WhenAll(Enumerable.Range(0, 500).Select(_ => Task.Run(() => strict.RecordFailure("a@x.com", "1.1.1.1"))));
        Assert.NotNull(strict.CheckBlocked("a@x.com", "1.1.1.1"));
    }
}
