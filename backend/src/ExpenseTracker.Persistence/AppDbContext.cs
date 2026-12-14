using ExpenseTracker.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Persistence;

/// <summary>Single DbContext for all modules (technical-design.md D-04). Entity configuration is per entity;
/// tables for later modules are added in their own phase.</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Expense> Expenses => Set<Expense>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
