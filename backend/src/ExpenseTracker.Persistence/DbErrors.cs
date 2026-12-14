using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ExpenseTracker.Persistence;

/// <summary>Maps PostgreSQL errors to application meaning (technical-design.md 10.3).</summary>
public static class DbErrors
{
    public const string UniqueViolation = "23505";
    public const string ForeignKeyViolation = "23503";
    public const string Deadlock = "40P01";
    public const string SerializationFailure = "40001";

    public static PostgresException? Postgres(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException!)
        {
            if (e is PostgresException pg) return pg;
            if (e.InnerException is null) break;
        }
        return null;
    }

    public static bool IsUniqueViolation(Exception ex, string constraintName) =>
        Postgres(ex) is { SqlState: UniqueViolation } pg &&
        string.Equals(pg.ConstraintName, constraintName, StringComparison.Ordinal);

    /// <summary>Deadlock or serialization failure: safe to retry the whole transaction.</summary>
    public static bool IsRetryable(Exception ex) =>
        Postgres(ex) is { SqlState: Deadlock or SerializationFailure };

    /// <summary>Database unavailable, timed out or out of connections: report 503, nothing changed.</summary>
    public static bool IsUnavailable(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException!)
        {
            switch (e)
            {
                case PostgresException pg:
                    return pg.SqlState is "57014" or "53300" or Deadlock or SerializationFailure
                        || pg.SqlState.StartsWith("08", StringComparison.Ordinal)
                        || pg.SqlState.StartsWith("57P", StringComparison.Ordinal);
                case NpgsqlException { IsTransient: true }:
                case TimeoutException:
                case System.Net.Sockets.SocketException:
                    return true;
            }
            if (e.InnerException is null) break;
        }
        return false;
    }
}

/// <summary>Retries a unit of work on deadlock / serialization failure, at most twice (technical-design.md 5.5).</summary>
public static class DbRetry
{
    public const int MaxRetries = 2;

    public static async Task<T> ExecuteAsync<T>(Func<Task<T>> work, Func<TimeSpan, Task>? delay = null)
    {
        delay ??= d => Task.Delay(d);
        for (var attempt = 0; ; attempt++)
        {
            try { return await work(); }
            catch (Exception ex) when (attempt < MaxRetries && DbErrors.IsRetryable(ex))
            {
                await delay(TimeSpan.FromMilliseconds(25 * (attempt + 1)));
            }
        }
    }
}
