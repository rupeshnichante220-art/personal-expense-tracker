using ExpenseTracker.Api.Contracts;
using FluentValidation;

namespace ExpenseTracker.Api.Validation;

/// <summary>
/// Login only checks presence. Password strength rules are deliberately not applied, so the response
/// never reveals them (authentication.md 6.2); every other failure is the generic 401.
/// </summary>
public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Email is required.");
        RuleFor(x => x.Password).Must(v => !string.IsNullOrEmpty(v)).WithMessage("Password is required.");
    }
}
