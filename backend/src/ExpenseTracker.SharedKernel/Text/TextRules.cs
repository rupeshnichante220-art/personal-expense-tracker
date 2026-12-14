using System.Globalization;
using System.Text;

namespace ExpenseTracker.SharedKernel.Text;

/// <summary>Shared text checks that mirror the database definitions (varchar counts characters, not bytes).</summary>
public static class TextRules
{
    /// <summary>Number of Unicode characters (code points), as PostgreSQL's char_length counts them.</summary>
    public static int CharCount(string value)
    {
        var n = 0;
        foreach (var _ in value.EnumerateRunes()) n++;
        return n;
    }

    /// <summary>
    /// True when the text contains a control character. Also covers the line and paragraph
    /// separators, which PostgreSQL's [[:cntrl:]] class rejects in a UTF-8 locale, so a value that
    /// passes here can never trip the database check constraints.
    /// </summary>
    public static bool HasControlCharacters(string value)
    {
        foreach (var rune in value.EnumerateRunes())
        {
            var cat = Rune.GetUnicodeCategory(rune);
            if (cat is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
                return true;
        }
        return false;
    }
}
