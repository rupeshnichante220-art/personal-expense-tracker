using ExpenseTracker.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExpenseTracker.Persistence.Configurations;

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> b)
    {
        b.ToTable("sessions", t =>
        {
            t.HasCheckConstraint("ck_sessions_hash_length", "octet_length(refresh_token_hash) = 32");
            t.HasCheckConstraint("ck_sessions_prev_hash_length",
                "previous_refresh_token_hash IS NULL OR octet_length(previous_refresh_token_hash) = 32");
            t.HasCheckConstraint("ck_sessions_rotation_pair",
                "(previous_refresh_token_hash IS NULL) = (rotated_at IS NULL)");
            t.HasCheckConstraint("ck_sessions_expiry", "expires_at <= absolute_expires_at");
            t.HasCheckConstraint("ck_sessions_absolute", "absolute_expires_at > created_at");
        });
        b.HasKey(s => s.Id).HasName("pk_sessions");
        b.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(s => s.UserId).HasColumnName("user_id");
        b.Property(s => s.RefreshTokenHash).HasColumnName("refresh_token_hash").HasColumnType("bytea");
        b.Property(s => s.PreviousRefreshTokenHash).HasColumnName("previous_refresh_token_hash").HasColumnType("bytea");
        b.Property(s => s.RotatedAt).HasColumnName("rotated_at");
        b.Property(s => s.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        b.Property(s => s.LastRefreshedAt).HasColumnName("last_refreshed_at").HasDefaultValueSql("now()");
        b.Property(s => s.ExpiresAt).HasColumnName("expires_at");
        b.Property(s => s.AbsoluteExpiresAt).HasColumnName("absolute_expires_at");
        b.Property(s => s.RevokedAt).HasColumnName("revoked_at");

        b.HasOne<User>().WithMany().HasForeignKey(s => s.UserId)
            .HasConstraintName("fk_sessions_user").OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(s => s.RefreshTokenHash).IsUnique().HasDatabaseName("ux_sessions_refresh_hash");
        b.HasIndex(s => s.PreviousRefreshTokenHash).HasDatabaseName("ix_sessions_previous_hash")
            .HasFilter("previous_refresh_token_hash IS NOT NULL");
        b.HasIndex(s => s.UserId).HasDatabaseName("ix_sessions_user");
        b.HasIndex(s => s.ExpiresAt).HasDatabaseName("ix_sessions_expires_at");
    }
}
