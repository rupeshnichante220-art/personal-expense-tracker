using ExpenseTracker.Identity.Configuration;
using ExpenseTracker.Identity.Passwords;
using ExpenseTracker.Identity.Throttling;
using ExpenseTracker.Identity.Tokens;
using ExpenseTracker.Persistence;
using ExpenseTracker.Persistence.Entities;
using ExpenseTracker.SharedKernel.Errors;
using ExpenseTracker.SharedKernel.Security;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Identity;

/// <summary>
/// Register, login, refresh and logout (authentication.md; technical-design.md 6.6 and 9.2).
/// Inputs are already validated by the API layer; this class owns the rules that need the database.
/// Never logs passwords, tokens, hashes or emails (AUTH-BR-09).
/// </summary>
public sealed class AuthService(
    AppDbContext db,
    IPasswordHasher hasher,
    ITokenService tokens,
    ILoginThrottle throttle,
    ICategoryProvisioning provisioning,
    IClock clock,
    IOptions<AuthOptions> authOptions,
    ILogger<AuthService> log)
{
    public const string EmailUniqueConstraint = "ux_users_email";
    private readonly AuthOptions _auth = authOptions.Value;

    // ------------------------------------------------------------------ register

    public async Task<Result<AuthTokens>> RegisterAsync(string fullName, string email, string password, CancellationToken ct)
    {
        // Hash outside the transaction: it is the slow step and must not hold a connection.
        var hash = await hasher.HashAsync(password, ct);
        var now = clock.UtcNow;
        var user = new User { Id = Guid.CreateVersion7(), FullName = fullName, Email = email, PasswordHash = hash, CreatedAt = now, UpdatedAt = now };
        var (session, refreshToken) = NewSession(user.Id, now);

        try
        {
            await DbRetry.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                db.Users.Add(user);
                // User, default categories and session commit or roll back together (AUTH-FR-07, AUTH-AC-01).
                await provisioning.ProvisionDefaultCategoriesAsync(user.Id, ct);
                db.Sessions.Add(session);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return 0;
            });
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex, EmailUniqueConstraint))
        {
            // The database, not a pre-check, decides: two simultaneous registrations yield one 201 and one 409 (AUTH-AC-04).
            log.LogInformation("Registration rejected: email already registered.");
            return AppError.EmailAlreadyRegistered();
        }

        log.LogInformation("User registered. UserId={UserId} SessionId={SessionId}", user.Id, session.Id);
        return Result<AuthTokens>.Ok(BuildTokens(user.Id, user.FullName, user.Email, session, refreshToken));
    }

    // ------------------------------------------------------------------ login

    public async Task<Result<AuthTokens>> LoginAsync(string normalizedEmail, string password, string clientIp, CancellationToken ct)
    {
        // Checked before credentials, so a blocked caller is refused even with the right password (AUTH-AC-18).
        if (throttle.CheckBlocked(normalizedEmail, clientIp) is { } wait)
        {
            log.LogWarning("Login rate limit hit. Ip={Ip}", clientIp);
            return AppError.RateLimited(wait);
        }

        // Over-long passwords cannot be valid: refuse without running the expensive hash (EC-10).
        if (PasswordRules.Length(password) > PasswordRules.MaxLength)
            return LoginFailed(normalizedEmail, clientIp, "PasswordTooLong");

        // lower(email) matches the unique index ux_users_email.
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, ct);
        if (user is null)
        {
            await hasher.VerifyDummyAsync(password, ct); // same cost as a real check
            return LoginFailed(normalizedEmail, clientIp, "UnknownEmail");
        }
        if (!await hasher.VerifyAsync(password, user.PasswordHash, ct))
            return LoginFailed(normalizedEmail, clientIp, "WrongPassword");

        throttle.RecordSuccess(normalizedEmail, clientIp);
        var now = clock.UtcNow;

        // Upgrade the hash when Argon2 parameters have been raised (confirmed recommendation).
        if (hasher.NeedsRehash(user.PasswordHash))
        {
            user.PasswordHash = await hasher.HashAsync(password, ct);
            user.UpdatedAt = now;
        }

        var (session, refreshToken) = NewSession(user.Id, now);
        db.Sessions.Add(session);
        await db.SaveChangesAsync(ct);

        log.LogInformation("Login succeeded. UserId={UserId} SessionId={SessionId}", user.Id, session.Id);
        return Result<AuthTokens>.Ok(BuildTokens(user.Id, user.FullName, user.Email, session, refreshToken));
    }

    private Result<AuthTokens> LoginFailed(string normalizedEmail, string ip, string reason)
    {
        throttle.RecordFailure(normalizedEmail, ip);
        log.LogInformation("Login failed. Reason={Reason} Ip={Ip}", reason, ip);
        return AppError.InvalidCredentials(); // identical for every cause (AUTH-AC-05)
    }

    // ------------------------------------------------------------------ refresh

    public async Task<Result<AuthTokens>> RefreshAsync(string? presentedToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(presentedToken) || presentedToken.Length > 128)
            return AppError.Unauthenticated();

        var oldHash = tokens.HashRefreshToken(presentedToken);
        var now = clock.UtcNow;
        var newToken = tokens.GenerateRefreshToken();
        var newHash = tokens.HashRefreshToken(newToken);
        var nowUtc = now.UtcDateTime;
        var slidingUtc = now.AddDays(_auth.RefreshSlidingDays).UtcDateTime;

        // Compare-and-swap rotation: exactly one of several simultaneous refreshes can match the current hash
        // of a live session (technical-design.md 6.6). The sliding expiry never passes the absolute limit.
        var rows = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE sessions
               SET previous_refresh_token_hash = refresh_token_hash,
                   refresh_token_hash = {newHash},
                   rotated_at = {nowUtc},
                   last_refreshed_at = {nowUtc},
                   expires_at = LEAST({slidingUtc}, absolute_expires_at)
             WHERE refresh_token_hash = {oldHash}
               AND revoked_at IS NULL
               AND expires_at > {nowUtc}
               AND absolute_expires_at > {nowUtc}
            """, ct);

        if (rows == 1)
        {
            var row = await db.Sessions.AsNoTracking()
                .Where(s => s.RefreshTokenHash == newHash)
                .Join(db.Users, s => s.UserId, u => u.Id, (s, u) => new { Session = s, User = u })
                .FirstOrDefaultAsync(ct);
            if (row is null || row.Session.RevokedAt is not null) return AppError.Unauthenticated(); // revoked in the gap
            log.LogInformation("Session refreshed. UserId={UserId} SessionId={SessionId}", row.User.Id, row.Session.Id);
            return Result<AuthTokens>.Ok(BuildTokens(row.User.Id, row.User.FullName, row.User.Email, row.Session, newToken));
        }

        return await ExplainFailedRefreshAsync(oldHash, now, ct);
    }

    /// <summary>The token did not match a live session: decide between "unknown", "ended" and "reuse" (AUTH-FR-22, EC-14, EC-15).</summary>
    private async Task<Result<AuthTokens>> ExplainFailedRefreshAsync(byte[] presentedHash, DateTimeOffset now, CancellationToken ct)
    {
        var session = await db.Sessions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.RefreshTokenHash == presentedHash || s.PreviousRefreshTokenHash == presentedHash, ct);
        if (session is null)
        {
            log.LogInformation("Refresh failed: unknown token.");
            return AppError.Unauthenticated();
        }

        var isCurrent = session.RefreshTokenHash.AsSpan().SequenceEqual(presentedHash);
        if (isCurrent)
        {
            // Current token of a session that is revoked or past a limit (E-17): mark it ended.
            await RevokeAsync(session.Id, now, ct);
            log.LogInformation("Refresh failed: session ended. SessionId={SessionId}", session.Id);
            return AppError.Unauthenticated();
        }

        // A token that was already rotated. Within the grace window this is a benign race between two tabs.
        var grace = TimeSpan.FromSeconds(_auth.RefreshGraceSeconds);
        if (session.RevokedAt is null && session.RotatedAt is { } rotatedAt && now - rotatedAt <= grace)
        {
            log.LogInformation("Refresh race within grace window. SessionId={SessionId}", session.Id);
            return AppError.RefreshInProgress();
        }

        // Possible theft: revoke the whole session; the newest token stops working too.
        await RevokeAsync(session.Id, now, ct);
        log.LogWarning("Refresh token reuse detected; session revoked. SessionId={SessionId} UserId={UserId}", session.Id, session.UserId);
        return AppError.Unauthenticated();
    }

    // ------------------------------------------------------------------ logout

    /// <summary>Idempotent: always succeeds, even with no usable credential (AUTH-FR-28).</summary>
    public async Task LogoutAsync(string? refreshToken, string? accessToken, CancellationToken ct)
    {
        var sessionId = await ResolveSessionAsync(refreshToken, accessToken, ct);
        if (sessionId is null) return;
        if (await RevokeAsync(sessionId.Value, clock.UtcNow, ct))
            log.LogInformation("Logout. SessionId={SessionId}", sessionId);
    }

    private async Task<Guid?> ResolveSessionAsync(string? refreshToken, string? accessToken, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(refreshToken) && refreshToken.Length <= 128)
        {
            var hash = tokens.HashRefreshToken(refreshToken);
            var id = await db.Sessions.AsNoTracking()
                .Where(s => s.RefreshTokenHash == hash || s.PreviousRefreshTokenHash == hash)
                .Select(s => (Guid?)s.Id).FirstOrDefaultAsync(ct);
            if (id is not null) return id;
        }
        if (!string.IsNullOrEmpty(accessToken))
            return await tokens.TryReadSessionIdIgnoringLifetimeAsync(accessToken);
        return null;
    }

    /// <summary>Sets revoked_at once; returns whether this call did it.</summary>
    private async Task<bool> RevokeAsync(Guid sessionId, DateTimeOffset now, CancellationToken ct)
    {
        var at = (DateTimeOffset?)now;
        var rows = await db.Sessions.Where(s => s.Id == sessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.RevokedAt, at), ct);
        return rows > 0;
    }

    // ------------------------------------------------------------------ helpers

    private (Session Session, string RefreshToken) NewSession(Guid userId, DateTimeOffset now)
    {
        var refresh = tokens.GenerateRefreshToken();
        var absolute = now.AddDays(_auth.RefreshAbsoluteDays);
        var sliding = now.AddDays(_auth.RefreshSlidingDays);
        var session = new Session
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            RefreshTokenHash = tokens.HashRefreshToken(refresh),
            CreatedAt = now,
            LastRefreshedAt = now,
            ExpiresAt = sliding < absolute ? sliding : absolute,
            AbsoluteExpiresAt = absolute,
        };
        return (session, refresh);
    }

    private AuthTokens BuildTokens(Guid userId, string fullName, string email, Session session, string refreshToken)
    {
        var access = tokens.CreateAccessToken(userId, session.Id);
        return new AuthTokens(
            new AuthenticatedUser(userId, fullName, email),
            access.Value,
            (int)_auth.AccessTokenLifetime.TotalSeconds,
            refreshToken,
            session.ExpiresAt);
    }
}
