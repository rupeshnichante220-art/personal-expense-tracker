using ExpenseTracker.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExpenseTracker.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users", t =>
        {
            t.HasCheckConstraint("ck_users_full_name",
                "full_name = btrim(full_name) AND char_length(full_name) >= 1 AND full_name !~ '[[:cntrl:]]'");
            t.HasCheckConstraint("ck_users_email",
                "email = btrim(email) AND char_length(email) >= 3 AND email !~ '[[:space:][:cntrl:]]'");
        });
        b.HasKey(u => u.Id).HasName("pk_users");
        b.Property(u => u.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(u => u.FullName).HasColumnName("full_name").HasMaxLength(100).IsRequired();
        b.Property(u => u.Email).HasColumnName("email").HasMaxLength(254).IsRequired();
        b.Property(u => u.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
        b.Property(u => u.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        b.Property(u => u.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
        // ux_users_email is an expression index (unique on lower(email)); EF cannot model it,
        // so the migration creates it with raw SQL (see database-design.md 3.1).
    }
}
