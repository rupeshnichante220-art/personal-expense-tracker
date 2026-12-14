using ExpenseTracker.SharedKernel.Errors;
using FluentValidation.Results;

namespace ExpenseTracker.Api.Validation;

public static class ValidationExtensions
{
    /// <summary>First message per field, field names in camelCase to match the JSON contract.</summary>
    public static AppError ToAppError(this ValidationResult result)
    {
        var fields = result.Errors
            .GroupBy(e => e.PropertyName)
            .Select(g => new FieldError(CamelCase(g.Key), g.First().ErrorMessage))
            .ToList();
        return AppError.Validation(fields);
    }

    private static string CamelCase(string name) => name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
