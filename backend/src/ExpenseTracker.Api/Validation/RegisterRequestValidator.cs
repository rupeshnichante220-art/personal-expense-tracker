using System.Text.RegularExpressions;
using ExpenseTracker.Api.Contracts;
using ExpenseTracker.Identity.Passwords;
using ExpenseTracker.SharedKernel.Text;
using FluentValidation;

namespace ExpenseTracker.Api.Validation;

/// <summary>Registration rules, authentication.md section 6.1. One message per field; every failing field is reported.</summary>
public sealed partial class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public const int MaxNameLength = 100;
    public const int MaxEmailLength = 254;
    private const int MaxLocalPartLength = 64;

    // Pragmatic format check: one "@", a non-empty local part, a dotted domain with a 2+ character last label, no whitespace.
    [GeneratedRegex(@"^[^\s@]+@[^\s@.]+(\.[^\s@.]+)*\.[^\s@.]{2,}$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailFormat();

    public RegisterRequestValidator()
    {
        RuleFor(x => x.FullName).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Full name is required.")
            .Must(v => TextRules.CharCount(v!.Trim()) <= MaxNameLength).WithMessage("Full name must be at most 100 characters.")
            .Must(v => !TextRules.HasControlCharacters(v!.Trim())).WithMessage("Full name contains invalid characters.");

        RuleFor(x => x.Email).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Email is required.")
            .Must(v => TextRules.CharCount(v!.Trim()) <= MaxEmailLength).WithMessage("Email must be at most 254 characters.")
            .Must(IsValidEmail).WithMessage("Enter a valid email address.");

        RuleFor(x => x.Password).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrEmpty(v)).WithMessage("Password is required.")
            .Must(v => PasswordRules.Length(v!) >= PasswordRules.MinLength).WithMessage("Password must be at least 8 characters.")
            .Must(v => PasswordRules.Length(v!) <= PasswordRules.MaxLength).WithMessage("Password must be at most 128 characters.")
            .Must(v => PasswordRules.HasLetter(v!)).WithMessage("Password must include at least one letter.")
            .Must(v => PasswordRules.HasDigit(v!)).WithMessage("Password must include at least one number.");

        RuleFor(x => x.ConfirmPassword).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrEmpty(v)).WithMessage("Confirm password is required.")
            .Must((x, v) => string.Equals(v, x.Password, StringComparison.Ordinal)).WithMessage("Passwords do not match.");
    }

    private static bool IsValidEmail(string? value)
    {
        var email = value!.Trim();
        var at = email.IndexOf('@');
        return at is > 0 and <= MaxLocalPartLength
               && !TextRules.HasControlCharacters(email)
               && EmailFormat().IsMatch(email);
    }
}
