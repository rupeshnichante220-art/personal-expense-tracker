namespace ExpenseTracker.SharedKernel.Time;

/// <summary>
/// The only source of "now". Nothing else may call DateTime.UtcNow / DateTimeOffset.UtcNow
/// (technical-design.md 5.3) so time-limit rules can be tested deterministically.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
