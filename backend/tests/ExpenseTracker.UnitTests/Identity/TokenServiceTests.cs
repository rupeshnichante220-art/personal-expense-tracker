using System.Text;
using ExpenseTracker.Identity.Configuration;
using ExpenseTracker.Identity.Tokens;
using ExpenseTracker.UnitTests.Support;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ExpenseTracker.UnitTests.Identity;

public class TokenServiceTests
{
    private readonly FakeClock _clock = new();
    private readonly JwtOptions _jwt = TestOptions.Jwt();
    private readonly AuthOptions _auth = TestOptions.Auth();
    private readonly JsonWebTokenHandler _handler = new();

    private TokenService Service() => new(TestOptions.Of(_jwt), TestOptions.Of(_auth), _clock);

    private Task<TokenValidationResult> Validate(string token, bool validateLifetime = true) =>
        _handler.ValidateTokenAsync(token, TokenValidation.Create(_jwt, _auth, _clock, validateLifetime));

    [Fact]
    public async Task Access_token_carries_only_user_and_session_ids_and_expires_after_60_minutes()
    {
        var (user, session) = (Guid.NewGuid(), Guid.NewGuid());
        var token = Service().CreateAccessToken(user, session);
        var jwt = new JsonWebToken(token.Value);

        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal(user.ToString(), jwt.GetClaim("sub").Value);
        Assert.Equal(session.ToString(), jwt.GetClaim("sid").Value);
        Assert.Equal(_clock.UtcNow.AddMinutes(60), token.ExpiresAt);
        Assert.Equal(_clock.UtcNow.AddMinutes(60).ToUnixTimeSeconds(), new DateTimeOffset(jwt.ValidTo, TimeSpan.Zero).ToUnixTimeSeconds());
        // No personal data inside the token (authentication.md 7.5).
        Assert.DoesNotContain(jwt.Claims, c => c.Type is "email" or "name" or "given_name" or "unique_name");
        Assert.True((await Validate(token.Value)).IsValid);
    }

    // AUTH-AC-06 / T-TOK-04, T-TOK-05, T-TOK-25: accepted at T+59, rejected at T+61, 30 s tolerance.
    [Theory]
    [InlineData(59 * 60, true)]
    [InlineData(60 * 60, true)]
    [InlineData(60 * 60 + 30, true)]      // within the 30-second clock tolerance
    [InlineData(60 * 60 + 31, false)]
    [InlineData(61 * 60, false)]
    public async Task Access_token_lifetime_boundaries(int secondsAfterIssue, bool expectedValid)
    {
        var token = Service().CreateAccessToken(Guid.NewGuid(), Guid.NewGuid());
        _clock.Advance(TimeSpan.FromSeconds(secondsAfterIssue));
        Assert.Equal(expectedValid, (await Validate(token.Value)).IsValid);
    }

    [Fact]
    public async Task Token_used_before_its_not_before_time_is_rejected_beyond_tolerance()
    {
        var future = new FakeClock(_clock.UtcNow.AddMinutes(10));
        var token = new TokenService(TestOptions.Of(_jwt), TestOptions.Of(_auth), future).CreateAccessToken(Guid.NewGuid(), Guid.NewGuid());
        Assert.False((await Validate(token.Value)).IsValid);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var other = new TokenService(TestOptions.Of(TestOptions.Jwt("a-completely-different-signing-key-0123456789ab")), TestOptions.Of(_auth), _clock);
        Assert.False((await Validate(other.CreateAccessToken(Guid.NewGuid(), Guid.NewGuid()).Value)).IsValid);
    }

    [Fact]
    public async Task Tampered_payload_is_rejected()
    {
        var user = Guid.NewGuid();
        var token = Service().CreateAccessToken(user, Guid.NewGuid()).Value;
        var parts = token.Split('.');
        var original = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1]));
        var payload = original.Replace(user.ToString(), Guid.NewGuid().ToString()); // pretend to be someone else
        Assert.NotEqual(original, payload);

        var forged = $"{parts[0]}.{Base64UrlEncoder.Encode(payload)}.{parts[2]}";
        Assert.False((await Validate(forged)).IsValid);
    }

    [Fact]
    public async Task Unsigned_none_algorithm_token_is_rejected()
    {
        var header = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        var exp = _clock.UtcNow.AddHours(1).ToUnixTimeSeconds();
        var payload = Base64UrlEncoder.Encode(
            $"{{\"sub\":\"{Guid.NewGuid()}\",\"sid\":\"{Guid.NewGuid()}\",\"iss\":\"{_jwt.Issuer}\",\"aud\":\"{_jwt.Audience}\",\"exp\":{exp}}}");
        Assert.False((await Validate($"{header}.{payload}.")).IsValid);
    }

    [Fact]
    public async Task Token_using_a_different_hmac_algorithm_is_rejected()
    {
        // Algorithm is pinned to HS256: HS512 with the right key must still fail.
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            Expires = _clock.UtcNow.AddHours(1).UtcDateTime,
            Claims = new Dictionary<string, object> { ["sub"] = Guid.NewGuid().ToString(), ["sid"] = Guid.NewGuid().ToString() },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SigningKey.PadRight(64, 'x'))), SecurityAlgorithms.HmacSha512),
        };
        Assert.False((await Validate(_handler.CreateToken(descriptor))).IsValid);
    }

    [Fact]
    public async Task Wrong_issuer_or_audience_is_rejected()
    {
        var other = new TokenService(TestOptions.Of(new JwtOptions { SigningKey = TestOptions.SigningKey, Issuer = "someone-else" }), TestOptions.Of(_auth), _clock);
        Assert.False((await Validate(other.CreateAccessToken(Guid.NewGuid(), Guid.NewGuid()).Value)).IsValid);

        var otherAud = new TokenService(TestOptions.Of(new JwtOptions { SigningKey = TestOptions.SigningKey, Audience = "other-app" }), TestOptions.Of(_auth), _clock);
        Assert.False((await Validate(otherAud.CreateAccessToken(Guid.NewGuid(), Guid.NewGuid()).Value)).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("abc.def.ghi")]
    public async Task Malformed_tokens_are_rejected(string token)
    {
        Assert.False((await Validate(token)).IsValid);
    }

    [Fact]
    public async Task Session_id_can_be_read_from_an_expired_but_correctly_signed_token()
    {
        var sid = Guid.NewGuid();
        var service = Service();
        var token = service.CreateAccessToken(Guid.NewGuid(), sid).Value;
        _clock.Advance(TimeSpan.FromHours(5));

        Assert.False((await Validate(token)).IsValid);
        Assert.Equal(sid, await service.TryReadSessionIdIgnoringLifetimeAsync(token));
    }

    [Fact]
    public async Task Session_id_is_not_read_from_a_forged_token()
    {
        var token = Service().CreateAccessToken(Guid.NewGuid(), Guid.NewGuid()).Value;
        var forged = token[..^3] + (token.EndsWith("AAA") ? "BBB" : "AAA");
        Assert.Null(await Service().TryReadSessionIdIgnoringLifetimeAsync(forged));
        Assert.Null(await Service().TryReadSessionIdIgnoringLifetimeAsync("garbage"));
    }

    [Fact]
    public void Refresh_tokens_are_256_bit_random_and_hashed_with_sha256()
    {
        var service = Service();
        var a = service.GenerateRefreshToken();
        var b = service.GenerateRefreshToken();

        Assert.NotEqual(a, b);
        Assert.Equal(32, Base64UrlEncoder.DecodeBytes(a).Length);
        Assert.Matches("^[A-Za-z0-9_-]+$", a); // base64url: safe in a cookie
        var hash = service.HashRefreshToken(a);
        Assert.Equal(32, hash.Length);
        Assert.Equal(hash, service.HashRefreshToken(a));
        Assert.NotEqual(hash, service.HashRefreshToken(b));
    }
}
