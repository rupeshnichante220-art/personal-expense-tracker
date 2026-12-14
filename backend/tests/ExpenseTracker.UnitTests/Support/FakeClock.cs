using ExpenseTracker.SharedKernel.Time;

namespace ExpenseTracker.UnitTests.Support;

public sealed class FakeClock(DateTimeOffset? start = null) : IClock
{
    // 2026-12-14 is the project's reference "today" (test-cases.md 1.3). Always UTC (offset 0), as Npgsql requires.
    public DateTimeOffset UtcNow { get; private set; } = start ?? new DateTimeOffset(2026, 12, 14, 6, 30, 0, TimeSpan.Zero);

    public void Advance(TimeSpan by) => UtcNow += by;
}
