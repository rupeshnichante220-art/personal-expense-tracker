namespace ExpenseTracker.SharedKernel.Errors;

/// <summary>Outcome of an application operation: a value or an expected <see cref="AppError"/>.</summary>
public sealed class Result<T>
{
    private readonly T? _value;
    private readonly AppError? _error;

    private Result(T value) { _value = value; }
    private Result(AppError error) { _error = error; }

    public bool IsSuccess => _error is null;
    public T Value => _error is null ? _value! : throw new InvalidOperationException("Result is a failure.");
    public AppError Error => _error ?? throw new InvalidOperationException("Result is a success.");

    public static Result<T> Ok(T value) => new(value);
    public static Result<T> Fail(AppError error) => new(error);

    public static implicit operator Result<T>(AppError error) => Fail(error);
}
