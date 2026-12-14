using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ExpenseTracker.Persistence;

/// <summary>Used only by `dotnet ef` (migrations, database update). Set EXPENSE_TRACKER_CONNECTION to target another database.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("EXPENSE_TRACKER_CONNECTION")
            ?? "Host=localhost;Port=5433;Database=expense_tracker;Username=expense_app;Password=expense_dev_password";
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
    }
}
