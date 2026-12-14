using System.Security.Cryptography;
using System.Text;
using ExpenseTracker.Identity.Configuration;
using Konscious.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Identity.Passwords;

public interface IPasswordHasher
{
    Task<string> HashAsync(string password, CancellationToken ct = default);
    Task<bool> VerifyAsync(string password, string encodedHash, CancellationToken ct = default);
    /// <summary>Burns the same CPU as a real verification so unknown emails cannot be told apart by timing (AUTH-BR-07).</summary>
    Task VerifyDummyAsync(string password, CancellationToken ct = default);
    /// <summary>True when the stored hash was made with weaker parameters than the current configuration.</summary>
    bool NeedsRehash(string encodedHash);
}

/// <summary>
/// Argon2id (D-08: bcrypt silently ignores bytes beyond 72, passwords may be 128 characters).
/// Encoded as <c>$argon2id$v=19$m=..,t=..,p=..$salt$hash</c> so parameters can be raised later.
/// </summary>
public sealed class Argon2PasswordHasher : IPasswordHasher
{
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const int Version = 19;

    private readonly Argon2Options _options;
    // CPU/memory protection: bounds simultaneous hashing (technical-design.md 9.5).
    private readonly SemaphoreSlim _concurrency = new(Math.Max(2, Environment.ProcessorCount));
    private readonly Lazy<string> _dummyHash;

    public Argon2PasswordHasher(IOptions<AuthOptions> options)
    {
        _options = options.Value.Argon2;
        _dummyHash = new Lazy<string>(() => HashCoreAsync("dummy-password-for-timing", CancellationToken.None).GetAwaiter().GetResult());
    }

    public Task<string> HashAsync(string password, CancellationToken ct = default) => Limited(() => HashCoreAsync(password, ct), ct);

    public async Task<bool> VerifyAsync(string password, string encodedHash, CancellationToken ct = default)
    {
        if (password.Length == 0 || !TryParse(encodedHash, out var m, out var t, out var p, out var salt, out var expected)) return false; // Argon2 cannot take an empty password
        var actual = await Limited(() => ComputeAsync(password, salt, m, t, p, expected.Length), ct);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    public async Task VerifyDummyAsync(string password, CancellationToken ct = default) =>
        await VerifyAsync(password, _dummyHash.Value, ct);

    public bool NeedsRehash(string encodedHash) =>
        !TryParse(encodedHash, out var m, out var t, out var p, out _, out _)
        || m != _options.MemoryKiB || t != _options.Iterations || p != _options.Parallelism;

    private async Task<string> HashCoreAsync(string password, CancellationToken ct)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = await ComputeAsync(password, salt, _options.MemoryKiB, _options.Iterations, _options.Parallelism, HashBytes);
        return $"$argon2id$v={Version}$m={_options.MemoryKiB},t={_options.Iterations},p={_options.Parallelism}${B64(salt)}${B64(hash)}";
    }

    private static async Task<byte[]> ComputeAsync(string password, byte[] salt, int memoryKiB, int iterations, int parallelism, int length)
    {
        var bytes = Encoding.UTF8.GetBytes(password);
        try
        {
            using var argon = new Argon2id(bytes)
            {
                Salt = salt,
                MemorySize = memoryKiB,
                Iterations = iterations,
                DegreeOfParallelism = parallelism,
            };
            return await argon.GetBytesAsync(length);
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private async Task<T> Limited<T>(Func<Task<T>> work, CancellationToken ct)
    {
        await _concurrency.WaitAsync(ct);
        try { return await work(); }
        finally { _concurrency.Release(); }
    }

    private static bool TryParse(string encoded, out int m, out int t, out int p, out byte[] salt, out byte[] hash)
    {
        m = t = p = 0; salt = hash = [];
        var parts = encoded.Split('$');
        // "", "argon2id", "v=19", "m=..,t=..,p=..", salt, hash
        if (parts.Length != 6 || parts[0] != "" || parts[1] != "argon2id" || parts[2] != $"v={Version}") return false;
        var kv = parts[3].Split(',');
        if (kv.Length != 3 || !kv[0].StartsWith("m=") || !kv[1].StartsWith("t=") || !kv[2].StartsWith("p=")) return false;
        if (!int.TryParse(kv[0][2..], out m) || !int.TryParse(kv[1][2..], out t) || !int.TryParse(kv[2][2..], out p)) return false;
        if (m < 8 || t < 1 || p < 1) return false;
        try { salt = FromB64(parts[4]); hash = FromB64(parts[5]); }
        catch (FormatException) { return false; }
        return salt.Length > 0 && hash.Length > 0;
    }

    private static string B64(byte[] data) => Convert.ToBase64String(data).TrimEnd('=');

    private static byte[] FromB64(string s)
    {
        var padded = s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
        return Convert.FromBase64String(padded);
    }
}
