using ExpenseTracker.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExpenseTracker.Persistence.Configurations;

internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> b)
    {
        b.ToTable("expenses", t =>
        {
            t.HasCheckConstraint("ck_expenses_title", "title = btrim(title) AND char_length(title) >= 1 AND title !~ '[[:cntrl:]]'");
            t.HasCheckConstraint("ck_expenses_amount", "amount > 0 AND amount <= 9999999.99");
            t.HasCheckConstraint("ck_expenses_date", "expense_date BETWEEN DATE '1900-01-01' AND DATE '2100-12-31'");
            t.HasCheckConstraint("ck_expenses_description", "description IS NULL OR (description = btrim(description) AND char_length(description) >= 1)");
        });
        b.HasKey(e => e.Id).HasName("pk_expenses");
        b.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(e => e.UserId).HasColumnName("user_id");
        b.Property(e => e.CategoryId).HasColumnName("category_id");
        b.Property(e => e.Title).HasColumnName("title").HasMaxLength(100).IsRequired();
        b.Property(e => e.Amount).HasColumnName("amount").HasColumnType("numeric(12,2)");
        b.Property(e => e.ExpenseDate).HasColumnName("expense_date").HasColumnType("date");
        b.Property(e => e.Description).HasColumnName("description").HasMaxLength(500);
        b.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        b.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        b.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).HasConstraintName("fk_expenses_user").OnDelete(DeleteBehavior.Restrict);
        // Composite key: the category must exist AND have the same owner (FR-03.7, G-9, AC-23).
        b.HasOne<Category>().WithMany()
            .HasForeignKey(e => new { e.CategoryId, e.UserId })
            .HasPrincipalKey(c => new { c.Id, c.UserId })
            .HasConstraintName("fk_expenses_category_owner").OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(e => new { e.UserId, e.ExpenseDate, e.CreatedAt, e.Id }).HasDatabaseName("ix_expenses_user_date")
            .IsDescending(false, true, true, true).IncludeProperties(e => new { e.Amount, e.CategoryId });
        b.HasIndex(e => new { e.UserId, e.CategoryId }).HasDatabaseName("ix_expenses_user_category");
    }
}
