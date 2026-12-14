using ExpenseTracker.Api.Contracts;
using ExpenseTracker.Api.Validation;

namespace ExpenseTracker.UnitTests.Validation;

public class LoginRequestValidatorTests
{
    private readonly LoginRequestValidator _validator = new();

    [Fact]
    public void Missing_email_and_password_are_reported()
    {
        var errors = _validator.Validate(new LoginRequest()).ToAppError().Fields!.ToDictionary(f => f.Field, f => f.Message);
        Assert.Equal("Email is required.", errors["email"]);
        Assert.Equal("Password is required.", errors["password"]);
    }

    [Theory]
    [InlineData("x")]                         // would fail registration rules...
    [InlineData("not-an-email")]              // ...and a malformed email: both fall through to the generic 401 (T-LOG-12)
    public void Strength_and_format_rules_are_not_applied_at_login(string value)
    {
        Assert.True(_validator.Validate(new LoginRequest { Email = value.Contains('@') ? value : "a@b.com", Password = value }).IsValid);
        Assert.True(_validator.Validate(new LoginRequest { Email = value, Password = "x" }).IsValid);
    }

    [Fact]
    public void Blank_email_is_missing_but_spaces_in_a_password_count_as_a_value()
    {
        Assert.False(_validator.Validate(new LoginRequest { Email = "   ", Password = "p" }).IsValid);
        Assert.True(_validator.Validate(new LoginRequest { Email = "a@b.com", Password = "   " }).IsValid);
    }
}
