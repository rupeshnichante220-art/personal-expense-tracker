using ExpenseTracker.Identity;
using ExpenseTracker.Identity.Passwords;
using ExpenseTracker.SharedKernel.Text;

namespace ExpenseTracker.UnitTests.SharedKernel;

public class TextRulesTests
{
    [Theory]
    [InlineData("", 0)] [InlineData("abc", 3)] [InlineData("🍕", 1)] [InlineData("a🍕b", 3)] [InlineData("é", 1)]
    public void CharCount_counts_code_points_like_postgres_char_length(string text, int expected) =>
        Assert.Equal(expected, TextRules.CharCount(text));

    [Theory]
    [InlineData("plain", false)] [InlineData("tab\there", true)] [InlineData("bell\u0007", true)]
    [InlineData("c1\u0085", true)] [InlineData("sep\u2028", true)] [InlineData("para\u2029", true)]
    [InlineData("🍕 emoji ok", false)] [InlineData("दे", false)]
    public void HasControlCharacters(string text, bool expected) =>
        Assert.Equal(expected, TextRules.HasControlCharacters(text));

    [Theory]
    [InlineData("  Asha@Example.COM ", "asha@example.com")] [InlineData("a@b.com", "a@b.com")] [InlineData("", "")] [InlineData(null, "")]
    public void Email_is_trimmed_and_lower_cased(string? input, string expected) =>
        Assert.Equal(expected, EmailNormalizer.Normalize(input));

    [Fact]
    public void Password_rule_helpers()
    {
        Assert.True(PasswordRules.HasLetter("12345678a")); Assert.False(PasswordRules.HasLetter("12345678!"));
        Assert.True(PasswordRules.HasLetter("密码12345678"));
        Assert.True(PasswordRules.HasDigit("abcdefg1")); Assert.False(PasswordRules.HasDigit("abcdefgh"));
        Assert.False(PasswordRules.HasDigit("abcdefg٣")); // only 0-9 count as a number
    }
}
