using System.Reflection;
using ExpenseTracker.Identity;
using ExpenseTracker.Ledger.Categories;
using ExpenseTracker.Persistence;
using ExpenseTracker.SharedKernel.Errors;

namespace ExpenseTracker.UnitTests.Architecture;

/// <summary>
/// Enforces technical-design.md 5.3 so the modular-monolith boundaries cannot erode silently:
/// modules reference only SharedKernel and Persistence; SharedKernel and Persistence never point back up.
/// Ledger and Reporting are added to the module list when they exist.
/// </summary>
public class LayeringTests
{
    private const string Prefix = "ExpenseTracker.";

    private static IEnumerable<string> ProjectReferences(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(n => n.StartsWith(Prefix, StringComparison.Ordinal));

    [Fact]
    public void SharedKernel_references_no_other_project() =>
        Assert.Empty(ProjectReferences(typeof(AppError).Assembly));

    [Fact]
    public void Persistence_references_only_SharedKernel() =>
        Assert.All(ProjectReferences(typeof(AppDbContext).Assembly), n => Assert.Equal("ExpenseTracker.SharedKernel", n));

    [Fact]
    public void Identity_references_only_SharedKernel_and_Persistence() =>
        Assert.All(ProjectReferences(typeof(AuthService).Assembly),
            n => Assert.Contains(n, new[] { "ExpenseTracker.SharedKernel", "ExpenseTracker.Persistence" }));

    [Fact]
    public void Ledger_references_only_SharedKernel_and_Persistence() =>
        Assert.All(ProjectReferences(typeof(CategoryService).Assembly),
            n => Assert.Contains(n, new[] { "ExpenseTracker.SharedKernel", "ExpenseTracker.Persistence" }));

    [Fact]
    public void Identity_does_not_reference_Ledger_directly() =>
        Assert.DoesNotContain("ExpenseTracker.Ledger", ProjectReferences(typeof(AuthService).Assembly)); // only the ICategoryProvisioning seam in SharedKernel

    [Fact]
    public void Identity_does_not_read_http_context_or_request_data()
    {
        // Identity receives the user id from ICurrentUser / the verified token, never from HTTP types (AUTH-FR-30).
        var types = typeof(AuthService).Assembly.GetTypes();
        Assert.DoesNotContain(types, t => t.GetConstructors().SelectMany(c => c.GetParameters())
            .Any(p => p.ParameterType.FullName?.StartsWith("Microsoft.AspNetCore.Http.", StringComparison.Ordinal) == true));
    }

    [Fact]
    public void Time_comes_only_from_IClock_in_module_code()
    {
        // Static check on source: nothing but SystemClock may read the system clock.
        var root = FindBackendRoot();
        var offenders = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}")
                        && !f.EndsWith("IClock.cs", StringComparison.Ordinal))
            .Where(f =>
            {
                var text = File.ReadAllText(f);
                return text.Contains("DateTime.UtcNow") || text.Contains("DateTimeOffset.UtcNow")
                       || text.Contains("DateTime.Now") || text.Contains("DateTimeOffset.Now");
            })
            .Select(Path.GetFileName)
            .ToList();
        Assert.Empty(offenders);
    }

    private static string FindBackendRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ExpenseTracker.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("ExpenseTracker.sln not found above the test output folder.");
    }
}
