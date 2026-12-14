using ExpenseTracker.Persistence;
using ExpenseTracker.Persistence.Entities;
using ExpenseTracker.SharedKernel.Errors;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Ledger.Categories;

/// <summary>
/// Category rules (category-management.md). Every query is scoped to the caller's user id (BR-04); anything that
/// does not match is reported as "not found" so another user's data is never revealed (CAT-FR-10).
/// The caller validates and trims the name (Api validators); the database constraints are the final guard.
/// </summary>
public sealed class CategoryService(AppDbContext db, IClock clock)
{
    public const string NameUniqueConstraint = "ux_categories_user_lowername";

    public static AppError NotFound() => new(ErrorCodes.NotFound, 404, "Category not found.");
    public static AppError NameExists() => new(ErrorCodes.CategoryNameExists, 409, "You already have a category with this name.");
    private static AppError ReplacementRequired() => new(ErrorCodes.ReplacementRequired, 409, "Choose a category to move the expenses to.");
    private static AppError NoReplacementAvailable() => new(ErrorCodes.NoReplacementAvailable, 409,
        "This category has expenses. Create another category first, then move them.");
    private static AppError InvalidReplacement() => new(ErrorCodes.InvalidReplacement, 400, "Select a valid category.");

    /// <summary>Alphabetical, ignoring case, not paginated (CAT-FR-04).</summary>
    public async Task<IReadOnlyList<CategoryView>> ListAsync(Guid userId, CancellationToken ct) =>
        await Owned(userId).OrderBy(c => c.Name.ToLower()).ThenBy(c => c.Id).Select(ToView).ToListAsync(ct);

    public async Task<Result<CategoryView>> GetAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var view = await Owned(userId).Where(c => c.Id == id).Select(ToView).FirstOrDefaultAsync(ct);
        return view is null ? Result<CategoryView>.Fail(NotFound()) : Result<CategoryView>.Ok(view);
    }

    public async Task<Result<CategoryView>> CreateAsync(Guid userId, string name, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var entity = new Category { Id = Guid.NewGuid(), UserId = userId, Name = name, CreatedAt = now, UpdatedAt = now };
        db.Categories.Add(entity);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex, NameUniqueConstraint))
        {
            // The database decides, so two simultaneous creates cannot both succeed (CAT-AC-05).
            db.Entry(entity).State = EntityState.Detached;
            return Result<CategoryView>.Fail(NameExists());
        }
        return Result<CategoryView>.Ok(new CategoryView(entity.Id, entity.Name, 0, entity.CreatedAt, entity.UpdatedAt));
    }

    public async Task<Result<CategoryView>> RenameAsync(Guid userId, Guid id, string name, CancellationToken ct)
    {
        var entity = await db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        if (entity is null) return Result<CategoryView>.Fail(NotFound());

        // Unchanged name: success without touching the row (CAT-FR-09). A case-only change is a real change.
        if (!string.Equals(entity.Name, name, StringComparison.Ordinal))
        {
            entity.Name = name;
            entity.UpdatedAt = clock.UtcNow;
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex, NameUniqueConstraint))
            {
                db.Entry(entity).State = EntityState.Detached;
                return Result<CategoryView>.Fail(NameExists());
            }
        }
        return await GetAsync(userId, id, ct);
    }

    /// <summary>
    /// Deletes a category, first moving its expenses to <paramref name="replacement"/> when it has any, in ONE transaction
    /// (technical-design.md 6.6). The target and replacement rows are locked FOR UPDATE in id order: a concurrent expense write
    /// either finishes first (and is moved) or waits and then fails the foreign key, so no expense is ever orphaned (CAT-FR-19).
    /// </summary>
    public async Task<Result<DeleteCategoryResult>> DeleteAsync(Guid userId, Guid id, string? replacement, CancellationToken ct)
    {
        Guid? replacementId = null;
        var replacementSupplied = !string.IsNullOrWhiteSpace(replacement);
        var replacementMalformed = false;
        if (replacementSupplied)
        {
            if (Guid.TryParse(replacement, out var parsed)) replacementId = parsed;
            else replacementMalformed = true;
        }

        return await DbRetry.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear(); // a retry must not see stale state
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var lockIds = new List<Guid> { id };
            if (replacementId is { } r && r != id) lockIds.Add(r);
            lockIds.Sort();
            var ids = lockIds.ToArray();
            var locked = await db.Categories
                .FromSqlInterpolated($"SELECT * FROM categories WHERE user_id = {userId} AND id = ANY({ids}) ORDER BY id FOR UPDATE")
                .AsNoTracking().Select(c => c.Id).ToListAsync(ct);

            if (!locked.Contains(id)) return Result<DeleteCategoryResult>.Fail(NotFound());

            var expenseCount = await db.Expenses.CountAsync(e => e.UserId == userId && e.CategoryId == id, ct);
            if (expenseCount == 0)
            {
                // Nothing to move: a supplied replacement is ignored (CAT-FR-17, EC-11).
                await db.Categories.Where(c => c.Id == id && c.UserId == userId).ExecuteDeleteAsync(ct);
                await tx.CommitAsync(ct);
                return Result<DeleteCategoryResult>.Ok(new DeleteCategoryResult(id, 0, null));
            }

            if (!await db.Categories.AnyAsync(c => c.UserId == userId && c.Id != id, ct))
                return Result<DeleteCategoryResult>.Fail(NoReplacementAvailable()); // E-08: nothing changes, the tx rolls back
            if (!replacementSupplied) return Result<DeleteCategoryResult>.Fail(ReplacementRequired());
            // Foreign, missing, malformed and same-as-target all give the identical answer (CAT-AC-08, CAT-AC-14).
            if (replacementMalformed || replacementId is null || replacementId == id || !locked.Contains(replacementId.Value))
                return Result<DeleteCategoryResult>.Fail(InvalidReplacement());

            var now = clock.UtcNow;
            var target = replacementId.Value;
            var moved = await db.Expenses.Where(e => e.UserId == userId && e.CategoryId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.CategoryId, target).SetProperty(e => e.UpdatedAt, now), ct);
            await db.Categories.Where(c => c.Id == id && c.UserId == userId).ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
            return Result<DeleteCategoryResult>.Ok(new DeleteCategoryResult(id, moved, target));
        });
    }

    private IQueryable<Category> Owned(Guid userId) => db.Categories.AsNoTracking().Where(c => c.UserId == userId);

    // Ordering is applied before this projection: EF cannot translate an ORDER BY over a constructed record.
    private System.Linq.Expressions.Expression<Func<Category, CategoryView>> ToView => c => new CategoryView(
        c.Id, c.Name,
        db.Expenses.Count(e => e.CategoryId == c.Id && e.UserId == c.UserId),
        c.CreatedAt, c.UpdatedAt);
}
