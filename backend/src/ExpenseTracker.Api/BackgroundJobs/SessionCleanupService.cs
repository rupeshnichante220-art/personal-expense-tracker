using ExpenseTracker.Identity.Sessions;
using ExpenseTracker.Identity.Throttling;

namespace ExpenseTracker.Api.BackgroundJobs;

/// <summary>Daily housekeeping: removes long-dead sessions and stale throttle counters (technical-design.md 5.5).</summary>
public sealed class SessionCleanupService(IServiceScopeFactory scopes, ILoginThrottle throttle, ILogger<SessionCleanupService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var removed = await scope.ServiceProvider.GetRequiredService<SessionCleanup>().RunAsync(stoppingToken);
                throttle.Prune();
                logger.LogInformation("Session cleanup removed {Count} sessions.", removed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A failed housekeeping run must never take the API down; it runs again tomorrow.
                logger.LogError(ex, "Session cleanup failed.");
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}
