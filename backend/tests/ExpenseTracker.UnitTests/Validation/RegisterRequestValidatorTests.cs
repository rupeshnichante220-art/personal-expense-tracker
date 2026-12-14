using ExpenseTracker.Api.Contracts;
using ExpenseTracker.Api.Validation;

namespace ExpenseTracker.UnitTests.Validation;

public class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    private static RegisterRequest Valid() => new()
    {
        FullName = "Asha Rao", Email = "asha@example.com", Password = "abcd1234", ConfirmPassword = "abcd1234",
    };

    private Dictionary<string, string> Errors(RegisterRequest request) =>
        _validator.Validate(request).ToAppError().Fields!.ToDictionary(f => f.Field, f => f.Message);

    [Fact]
    public void Valid_request_passes() => Assert.True(_validator.Validate(Valid()).IsValid);

    // T-REG-02 / T-REG-03
    [Fact]
    public void Empty_request_reports_all_four_fields_with_camelCase_names()
    {
        var errors = Errors(new RegisterRequest());
        Assert.Equal(new[] { "confirmPassword", "email", "fullName", "password" }, errors.Keys.Order());
        Assert.Equal("Full name is required.", errors["fullName"]);
        Assert.Equal("Email is required.", errors["email"]);
        Assert.Equal("Password is required.", errors["password"]);
        Assert.Equal("Confirm password is required.", errors["confirmPassword"]);
    }

    [Theory]
    [InlineData("fullName")] [InlineData("email")] [InlineData("password")] [InlineData("confirmPassword")]
    public void Each_missing_field_is_reported_alone(string field)
    {
        var request = Valid();
        switch (field)
        {
            case "fullName": request.FullName = null; break;
            case "email": request.Email = null; break;
            case "password": request.Password = null; request.ConfirmPassword = null; break;
            case "confirmPassword": request.ConfirmPassword = null; break;
        }
        Assert.Contains(field, Errors(request).Keys);
    }

    // T-REG-04
    [Theory]
    [InlineData("abc")] [InlineData("a@")] [InlineData("a@b")] [InlineData("@b.com")]
    [InlineData("a b@c.com")] [InlineData("a@@b.com")] [InlineData("a@b.c")] [InlineData("a@.com")]
    [InlineData("a@b..com")] [InlineData("a@b.com\u0007")]
    public void Invalid_email_formats_are_rejected(string email)
    {
        var request = Valid(); request.Email = email;
        Assert.Equal("Enter a valid email address.", Errors(request)["email"]);
    }

    [Theory]
    [InlineData("asha@example.com")] [InlineData("  Asha@Example.COM  ")] [InlineData("a.b+tag@sub.example.co.in")]
    public void Valid_email_formats_are_accepted(string email)
    {
        var request = Valid(); request.Email = email;
        Assert.True(_validator.Validate(request).IsValid);
    }

    // TC-AUTH-BND-04: 254 accepted, 255 rejected
    [Fact]
    public void Email_length_boundary_is_254()
    {
        string Make(int total)
        {
            // 64-char local part + "@" + domain labels, padded to exactly `total` characters
            var domain = "example.com";
            var fill = total - 64 - 1 - domain.Length - 1;
            var label = new string('d', fill);
            return new string('a', 64) + "@" + label + "." + domain;
        }
        var ok = Make(254); var tooLong = Make(255);
        Assert.Equal(254, ok.Length); Assert.Equal(255, tooLong.Length);

        var request = Valid(); request.Email = ok;
        Assert.True(_validator.Validate(request).IsValid);
        request.Email = tooLong;
        Assert.Equal("Email must be at most 254 characters.", Errors(request)["email"]);
    }

    // T-REG-07 / TC-AUTH-BND-01, 02
    [Theory]
    [InlineData(7, false)] [InlineData(8, true)] [InlineData(128, true)] [InlineData(129, false)]
    public void Password_length_boundaries(int length, bool valid)
    {
        var password = new string('a', length - 1) + "1";
        var request = Valid(); request.Password = password; request.ConfirmPassword = password;
        Assert.Equal(valid, _validator.Validate(request).IsValid);
    }

    [Fact]
    public void Password_length_messages()
    {
        var request = Valid(); request.Password = "abc123"; request.ConfirmPassword = "abc123";
        Assert.Equal("Password must be at least 8 characters.", Errors(request)["password"]);
        var longPw = new string('a', 128) + "1";
        request.Password = longPw; request.ConfirmPassword = longPw;
        Assert.Equal("Password must be at most 128 characters.", Errors(request)["password"]);
    }

    // T-REG-08
    [Theory]
    [InlineData("abcdefgh", "Password must include at least one number.")]
    [InlineData("12345678", "Password must include at least one letter.")]
    public void Password_needs_a_letter_and_a_number(string password, string message)
    {
        var request = Valid(); request.Password = password; request.ConfirmPassword = password;
        Assert.Equal(message, Errors(request)["password"]);
    }

    [Theory]
    [InlineData("abcd1234")] [InlineData("ab cd 123!")] [InlineData("        a1")] [InlineData("пароль123")] [InlineData("密码密码密码密码1")]
    public void Spaces_symbols_and_any_unicode_letter_are_allowed(string password)
    {
        var request = Valid(); request.Password = password; request.ConfirmPassword = password;
        Assert.True(_validator.Validate(request).IsValid);
    }

    [Fact]
    public void Password_length_counts_characters_not_bytes()
    {
        // 4 emoji + "abc1" = 8 characters (but 20 bytes): valid. Seven characters must still fail.
        var eight = "🔒🔒🔒🔒abc1";
        var request = Valid(); request.Password = eight; request.ConfirmPassword = eight;
        Assert.True(_validator.Validate(request).IsValid);
        var seven = "🔒🔒🔒abc1";
        request.Password = seven; request.ConfirmPassword = seven;
        Assert.Equal("Password must be at least 8 characters.", Errors(request)["password"]);
    }

    [Fact]
    public void Mismatched_confirmation_is_rejected()
    {
        var request = Valid(); request.ConfirmPassword = "abcd1235";
        Assert.Equal("Passwords do not match.", Errors(request)["confirmPassword"]);
        request.ConfirmPassword = "ABCD1234"; // case matters
        Assert.Contains("confirmPassword", Errors(request).Keys);
    }

    // T-REG-10 / TC-AUTH-VAL-05
    [Fact]
    public void Several_failures_are_reported_together()
    {
        var request = new RegisterRequest { FullName = "Asha", Email = "nope", Password = "abc", ConfirmPassword = "xyz" };
        Assert.Equal(new[] { "confirmPassword", "email", "password" }, Errors(request).Keys.Order());
    }

    // T-REG-11 / TC-AUTH-BND-03, TC-AUTH-VAL-06
    [Theory]
    [InlineData("     ")] [InlineData("")] [InlineData("Asha\u0007Rao")] [InlineData("Asha\u2028Rao")]
    public void Blank_or_control_character_names_are_rejected(string name)
    {
        var request = Valid(); request.FullName = name;
        Assert.Contains("fullName", Errors(request).Keys);
    }

    [Fact]
    public void Name_length_boundary_is_100_after_trimming()
    {
        var request = Valid();
        request.FullName = "  " + new string('n', 100) + "  ";
        Assert.True(_validator.Validate(request).IsValid);
        request.FullName = new string('n', 101);
        Assert.Equal("Full name must be at most 100 characters.", Errors(request)["fullName"]);
    }

    // T-REG-18 / EC-08: markup is data, not an error
    [Fact]
    public void Markup_and_emoji_in_the_name_are_accepted_as_plain_text()
    {
        var request = Valid();
        request.FullName = "<script>alert(1)</script> 🍕";
        Assert.True(_validator.Validate(request).IsValid);
    }
}
