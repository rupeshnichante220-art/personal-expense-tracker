using ExpenseTracker.Api.Contracts;
using ExpenseTracker.Api.Validation;

namespace ExpenseTracker.UnitTests.Validation;

public class CategoryRequestValidatorTests
{
    private static string? Check(string? name)
    {
        var r = new CategoryRequestValidator().Validate(new CategoryRequest { Name = name });
        return r.IsValid ? null : r.Errors[0].ErrorMessage;
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("   ")] [InlineData("\t\n")]
    public void Missing_or_blank_is_required(string? name) => Assert.Equal("Category name is required.", Check(name));

    [Fact] public void One_character_is_valid() => Assert.Null(Check("a"));
    [Fact] public void Fifty_characters_are_valid() => Assert.Null(Check(new string('a', 50)));
    [Fact] public void Fifty_one_characters_are_too_long() => Assert.Equal("Category name must be at most 50 characters.", Check(new string('a', 51)));
    [Fact] public void Length_is_measured_after_trimming() => Assert.Null(Check("  " + new string('a', 50) + "  "));
    [Fact] public void Characters_are_counted_not_utf16_units() => Assert.Null(Check(string.Concat(Enumerable.Repeat("😀", 50))));
    [Fact] public void Fifty_one_emoji_are_too_long() => Assert.NotNull(Check(string.Concat(Enumerable.Repeat("😀", 51))));

    [Theory]
    [InlineData("a\u0007b")] [InlineData("a\nb")] [InlineData("a\tb")] [InlineData("a\u2028b")] [InlineData("a\u0000b")]
    public void Control_characters_are_rejected(string name) => Assert.Equal("Category name contains invalid characters.", Check(name));

    [Theory]
    [InlineData("Food & Drink")] [InlineData("食べ物")] [InlineData("<script>")] [InlineData("a  b")] [InlineData("🍕")]
    public void Letters_of_any_language_punctuation_and_emoji_are_valid(string name) => Assert.Null(Check(name));
}
