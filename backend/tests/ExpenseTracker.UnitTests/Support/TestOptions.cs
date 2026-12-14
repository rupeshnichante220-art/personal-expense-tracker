using ExpenseTracker.Identity.Configuration;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.UnitTests.Support;

public static class TestOptions
{
    public const string SigningKey = "unit-test-signing-key-0123456789-abcdef-0123456789";

    public static IOptions<T> Of<T>(T value) where T : class => Microsoft.Extensions.Options.Options.Create(value);

    /// <summary>Cheap Argon2 so hashing tests run in milliseconds. Production defaults live in AuthOptions.</summary>
    public static AuthOptions Auth(int memoryKiB = 64, int iterations = 1) => new()
    {
        Argon2 = new Argon2Options { MemoryKiB = memoryKiB, Iterations = iterations, Parallelism = 1 },
    };

    public static JwtOptions Jwt(string? key = null) => new() { SigningKey = key ?? SigningKey };
}
