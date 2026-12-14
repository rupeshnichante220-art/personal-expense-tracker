using ExpenseTracker.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ExpenseTracker.UnitTests.SharedKernel;

public class DbErrorsTests
{
    private static PostgresException Pg(string sqlState, string? constraint = null) =>
        new("boom", "ERROR", "ERROR", sqlState, constraintName: constraint);

    [Fact]
    public void Unique_violation_is_recognised_by_sqlstate_and_constraint_name_even_when_wrapped()
    {
        var wrapped = new DbUpdateException("save failed", Pg("23505", "ux_users_email"));
        Assert.True(DbErrors.IsUniqueViolation(wrapped, "ux_users_email"));
        Assert.False(DbErrors.IsUniqueViolation(wrapped, "ux_other"));
        Assert.False(DbErrors.IsUniqueViolation(new DbUpdateException("x", Pg("23503", "ux_users_email")), "ux_users_email"));
        Assert.False(DbErrors.IsUniqueViolation(new InvalidOperationException("no pg"), "ux_users_email"));
    }

    [Theory]
    [InlineData("40P01", true)] [InlineData("40001", true)] [InlineData("23505", false)]
    public void Only_deadlock_and_serialization_failures_are_retryable(string sqlState, bool expected) =>
        Assert.Equal(expected, DbErrors.IsRetryable(new DbUpdateException("x", Pg(sqlState))));

    [Theory]
    [InlineData("57014", true)] [InlineData("53300", true)] [InlineData("08006", true)] [InlineData("57P01", true)]
    [InlineData("23505", false)] [InlineData("23514", false)]
    public void Unavailable_sqlstates_map_to_503(string sqlState, bool expected) =>
        Assert.Equal(expected, DbErrors.IsUnavailable(new InvalidOperationException("outer", Pg(sqlState))));

    [Fact]
    public void Timeouts_and_socket_failures_are_unavailable_but_logic_errors_are_not()
    {
        Assert.True(DbErrors.IsUnavailable(new TimeoutException()));
        Assert.True(DbErrors.IsUnavailable(new InvalidOperationException("x", new System.Net.Sockets.SocketException())));
        Assert.False(DbErrors.IsUnavailable(new InvalidOperationException("bug")));
    }

    [Fact]
    public async Task Retry_runs_the_work_again_after_a_deadlock_and_returns_its_result()
    {
        var attempts = 0;
        var result = await DbRetry.ExecuteAsync(() =>
        {
            attempts++;
            if (attempts < 3) throw new DbUpdateException("deadlock", Pg("40P01"));
            return Task.FromResult("done");
        }, _ => Task.CompletedTask);

        Assert.Equal("done", result);
        Assert.Equal(3, attempts); // first try + 2 retries
    }

    [Fact]
    public async Task Retry_gives_up_after_two_retries_and_surfaces_the_error()
    {
        var attempts = 0;
        await Assert.ThrowsAsync<DbUpdateException>(() => DbRetry.ExecuteAsync<int>(() =>
        {
            attempts++;
            throw new DbUpdateException("deadlock", Pg("40001"));
        }, _ => Task.CompletedTask));
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task Retry_does_not_repeat_non_retryable_failures()
    {
        var attempts = 0;
        await Assert.ThrowsAsync<DbUpdateException>(() => DbRetry.ExecuteAsync<int>(() =>
        {
            attempts++;
            throw new DbUpdateException("unique", Pg("23505", "ux_users_email"));
        }, _ => Task.CompletedTask));
        Assert.Equal(1, attempts);
    }
}
