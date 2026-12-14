using ExpenseTracker.Api.Contracts;
using ExpenseTracker.Ledger.Categories;
using ExpenseTracker.SharedKernel.Errors;
using ExpenseTracker.SharedKernel.Security;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ExpenseTracker.Api.Validation;

namespace ExpenseTracker.Api.Controllers;

/// <summary>
/// Categories (category-management.md section 7). The caller's id comes only from the verified token via ICurrentUser;
/// the global fallback policy already answers 401 before any action runs. An id that is not a valid GUID is "not found".
/// </summary>
[Route("api/categories")]
public sealed class CategoriesController(CategoryService categories, ICurrentUser user, IValidator<CategoryRequest> validator) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var items = await categories.ListAsync(user.UserId, ct);
        return Ok(new CategoryListResponse(items.Select(ToResponse).ToList()));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var categoryId)) return Error(CategoryService.NotFound());
        var result = await categories.GetAsync(user.UserId, categoryId, ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Error(result.Error);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CategoryRequest? request, CancellationToken ct)
    {
        request ??= new CategoryRequest();
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error(validation.ToAppError());

        var result = await categories.CreateAsync(user.UserId, request.Name!.Trim(), ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, ToResponse(result.Value)) : Error(WithNameField(result.Error));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Rename(string id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CategoryRequest? request, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var categoryId)) return Error(CategoryService.NotFound());
        request ??= new CategoryRequest();
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error(validation.ToAppError());

        var result = await categories.RenameAsync(user.UserId, categoryId, request.Name!.Trim(), ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Error(WithNameField(result.Error));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, [FromQuery] string? replacementCategoryId, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var categoryId)) return Error(CategoryService.NotFound());
        var result = await categories.DeleteAsync(user.UserId, categoryId, replacementCategoryId, ct);
        return result.IsSuccess
            ? Ok(new DeleteCategoryResponse(result.Value.DeletedCategoryId, result.Value.ReassignedExpenseCount, result.Value.ReplacementCategoryId))
            : Error(result.Error);
    }

    /// <summary>A duplicate name is also shown next to the name field.</summary>
    private static AppError WithNameField(AppError e) =>
        e.Code == ErrorCodes.CategoryNameExists ? e with { Fields = [new FieldError("name", e.Message)] } : e;

    private static CategoryResponse ToResponse(CategoryView c) => new(c.Id, c.Name, c.ExpenseCount, c.CreatedAt, c.UpdatedAt);
}
