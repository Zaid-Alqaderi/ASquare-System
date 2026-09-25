using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Identity.Domain.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Persistence.Configurations;

internal sealed class EmployeeSessionConfiguration : IEntityTypeConfiguration<EmployeeSession>
{
    public void Configure(EntityTypeBuilder<EmployeeSession> builder)
    {
        builder.ToTable("identity_employee_sessions", table =>
            table.HasCheckConstraint("ck_identity_employee_sessions_period", "expires_at > created_at"));
        builder.HasKey(session => session.Id).HasName("pk_identity_employee_sessions");
        builder.Property(session => session.Id).HasColumnName("id");
        builder.Property(session => session.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(session => session.BoundAuthenticationVersion).HasColumnName("bound_authentication_version").IsRequired();
        builder.Property(session => session.RefreshHash).HasColumnName("refresh_hash").HasMaxLength(128).IsRequired();
        builder.Property(session => session.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(session => session.FamilyStartedAt).HasColumnName("family_started_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(session => session.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(session => session.LastActivityAt).HasColumnName("last_activity_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(session => session.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.Property(session => session.ReplacedBySessionId).HasColumnName("replaced_by_session_id");
        builder.HasIndex(session => session.RefreshHash).IsUnique().HasFilter("revoked_at IS NULL")
            .HasDatabaseName("ux_identity_employee_sessions_active_refresh_hash");
        builder.HasIndex(session => new { session.EmployeeId, session.RevokedAt })
            .HasDatabaseName("ix_identity_employee_sessions_employee_revoked_at");
        builder.HasOne<Employee>().WithMany().HasForeignKey(session => session.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_employee_sessions_employee");
        builder.HasOne<EmployeeSession>().WithMany().HasForeignKey(session => session.ReplacedBySessionId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_employee_sessions_replaced_by_session");
    }
}
