using ExpenseTracker.Persistence;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Identity.Sessions;

/// <summary>Per-request check that makes logout immediate (AUTH-BR-04, AC-05): one primary-key lookup.</summary>
public interface ISessionValidator
{
    Task<bool> IsActiveAsync(Guid sessionId, Guid userId, CancellationToken ct = default);
}

public sealed class SessionValidator(AppDbContext db, IClock clock) : ISessionValidator
{
    public Task<bool> IsActiveAsync(Guid sessionId, Guid userId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        return db.Sessions.AsNoTracking().AnyAsync(s =>
            s.Id == sessionId && s.UserId == userId && s.RevokedAt == null &&
            s.ExpiresAt > now && s.AbsoluteExpiresAt > now, ct);
    }
}
