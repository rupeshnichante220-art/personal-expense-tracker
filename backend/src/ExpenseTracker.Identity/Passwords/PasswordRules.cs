using System.Text;
using ExpenseTracker.SharedKernel.Text;

namespace ExpenseTracker.Identity.Passwords;

/// <summary>Password policy (FR-01.3, BR-15): 8-128 characters, at least one letter and one digit; symbols and spaces allowed.</summary>
public static class PasswordRules
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public static int Length(string password) => TextRules.CharCount(password);

    /// <summary>"Letter" means any Unicode letter (confirmed assumption).</summary>
    public static bool HasLetter(string password) => password.EnumerateRunes().Any(Rune.IsLetter);

    /// <summary>"Number" means a digit 0-9.</summary>
    public static bool HasDigit(string password) => password.Any(c => c is >= '0' and <= '9');
}
