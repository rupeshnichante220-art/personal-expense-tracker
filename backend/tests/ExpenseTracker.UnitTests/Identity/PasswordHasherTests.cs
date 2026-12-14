using ExpenseTracker.Identity.Passwords;
using ExpenseTracker.UnitTests.Support;

namespace ExpenseTracker.UnitTests.Identity;

public class PasswordHasherTests
{
    private static Argon2PasswordHasher Create(int memory = 64, int iterations = 1) =>
        new(TestOptions.Of(TestOptions.Auth(memory, iterations)));

    [Fact]
    public async Task Hash_is_argon2id_encoded_and_never_contains_the_password()
    {
        var hash = await Create().HashAsync("Passw0rd1");

        Assert.StartsWith("$argon2id$v=19$m=64,t=1,p=1$", hash);
        Assert.DoesNotContain("Passw0rd1", hash);
        Assert.True(hash.Length <= 255, "must fit password_hash varchar(255)");
    }

    [Fact]
    public async Task Same_password_gives_different_hashes_because_each_has_its_own_salt()
    {
        var hasher = Create();
        Assert.NotEqual(await hasher.HashAsync("Passw0rd1"), await hasher.HashAsync("Passw0rd1"));
    }

    [Fact]
    public async Task Verify_accepts_the_right_password_and_rejects_others()
    {
        var hasher = Create();
        var hash = await hasher.HashAsync("Passw0rd1");

        Assert.True(await hasher.VerifyAsync("Passw0rd1", hash));
        Assert.False(await hasher.VerifyAsync("Passw0rd2", hash));
        Assert.False(await hasher.VerifyAsync("passw0rd1", hash));
        Assert.False(await hasher.VerifyAsync("", hash));
    }

    [Fact]
    public async Task Passwords_are_not_trimmed_and_all_128_characters_count()
    {
        var hasher = Create();
        var hash = await hasher.HashAsync(" abcd1234 ");
        Assert.True(await hasher.VerifyAsync(" abcd1234 ", hash));
        Assert.False(await hasher.VerifyAsync("abcd1234", hash));

        // bcrypt would ignore everything after byte 72 (D-08); Argon2id must not.
        var long1 = new string('a', 127) + "1";
        var long2 = new string('a', 127) + "2";
        var longHash = await hasher.HashAsync(long1);
        Assert.True(await hasher.VerifyAsync(long1, longHash));
        Assert.False(await hasher.VerifyAsync(long2, longHash));
    }

    [Fact]
    public async Task Unicode_password_round_trips()
    {
        var hasher = Create();
        var hash = await hasher.HashAsync("pässwörd-密码-🔒1");
        Assert.True(await hasher.VerifyAsync("pässwörd-密码-🔒1", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("plain-text-not-a-hash")]
    [InlineData("$argon2id$v=19$m=64,t=1,p=1$not-base64!$also-not")]
    [InlineData("$argon2i$v=19$m=64,t=1,p=1$c2FsdHNhbHQ$aGFzaA")]
    [InlineData("$argon2id$v=19$m=0,t=1,p=1$c2FsdHNhbHQ$aGFzaA")]
    public async Task Malformed_stored_hash_never_verifies_and_never_throws(string stored)
    {
        Assert.False(await Create().VerifyAsync("Passw0rd1", stored));
    }

    [Fact]
    public async Task NeedsRehash_is_true_only_when_parameters_differ_from_configuration()
    {
        var weak = Create(memory: 64, iterations: 1);
        var strong = Create(memory: 128, iterations: 2);
        var weakHash = await weak.HashAsync("Passw0rd1");

        Assert.False(weak.NeedsRehash(weakHash));
        Assert.True(strong.NeedsRehash(weakHash));
        Assert.True(strong.NeedsRehash("garbage"));
        // A hash made with old parameters still verifies with the new configuration, so login can upgrade it.
        Assert.True(await strong.VerifyAsync("Passw0rd1", weakHash));
    }

    [Fact]
    public async Task Dummy_verification_runs_without_error()
    {
        await Create().VerifyDummyAsync("anything");
    }
}
