using ExpenseTracker.Api.Contracts;
using ExpenseTracker.SharedKernel.Text;
using FluentValidation;

namespace ExpenseTracker.Api.Validation;

/// <summary>Category name rules, category-management.md section 6. Uniqueness is decided by the database, not here.</summary>
public sealed class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public const int MaxNameLength = 50;

    public CategoryRequestValidator()
    {
        RuleFor(x => x.Name).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Category name is required.")
            .Must(v => TextRules.CharCount(v!.Trim()) <= MaxNameLength).WithMessage("Category name must be at most 50 characters.")
            .Must(v => !TextRules.HasControlCharacters(v!.Trim())).WithMessage("Category name contains invalid characters.");
    }
}
