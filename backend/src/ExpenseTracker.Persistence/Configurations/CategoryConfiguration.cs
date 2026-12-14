using ExpenseTracker.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExpenseTracker.Persistence.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("categories", t => t.HasCheckConstraint("ck_categories_name",
            "name = btrim(name) AND char_length(name) >= 1 AND name !~ '[[:cntrl:]]'"));
        b.HasKey(c => c.Id).HasName("pk_categories");
        b.HasAlternateKey(c => new { c.Id, c.UserId }).HasName("uq_categories_id_user"); // target of the composite FK from expenses
        b.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(c => c.UserId).HasColumnName("user_id");
        b.Property(c => c.Name).HasColumnName("name").HasMaxLength(50).IsRequired();
        b.Property(c => c.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        b.Property(c => c.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
        b.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).HasConstraintName("fk_categories_user").OnDelete(DeleteBehavior.Restrict);
        // ux_categories_user_lowername is an expression index (unique on user_id, lower(name)); the migration creates it with raw SQL.
    }
}
