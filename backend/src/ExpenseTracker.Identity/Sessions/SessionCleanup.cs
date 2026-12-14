using ExpenseTracker.Persistence;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Identity.Sessions;

/// <summary>Housekeeping: deletes sessions that expired or were revoked more than 7 days ago (technical-design.md 5.5).</summary>
public sealed class SessionCleanup(AppDbContext db, IClock clock)
{
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    public Task<int> RunAsync(CancellationToken ct = default)
    {
        var cutoff = clock.UtcNow - Retention;
        // expires_at <= absolute_expires_at always holds, so expires_at covers both limits.
        return db.Sessions.Where(s => s.ExpiresAt < cutoff || (s.RevokedAt != null && s.RevokedAt < cutoff))
            .ExecuteDeleteAsync(ct);
    }
}
