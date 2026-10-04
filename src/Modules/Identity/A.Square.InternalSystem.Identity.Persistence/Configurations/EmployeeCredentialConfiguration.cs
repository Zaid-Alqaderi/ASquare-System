using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Persistence.Configurations;

internal sealed class EmployeeCredentialConfiguration : IEntityTypeConfiguration<EmployeeCredential>
{
    public void Configure(EntityTypeBuilder<EmployeeCredential> builder)
    {
        builder.ToTable("identity_employee_credentials", table =>
        {
            table.HasCheckConstraint("ck_identity_employee_credentials_hash", "btrim(password_hash) <> ''");
            table.HasCheckConstraint(
                "ck_identity_employee_credentials_authentication_version",
                "authentication_version >= 1");
            table.HasCheckConstraint(
                "ck_identity_employee_credentials_lockout",
                "failed_login_count >= 0 AND lockout_level BETWEEN 0 AND 4");
        });
        builder.HasKey(credential => credential.Id).HasName("pk_identity_employee_credentials");
        builder.Ignore(credential => credential.IsLocked);
        builder.Ignore(credential => credential.IsSuspended);
        builder.Property(credential => credential.Id).HasColumnName("id");
        builder.Property(credential => credential.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(credential => credential.PasswordHash).HasColumnName("password_hash").HasMaxLength(500).IsRequired();
        builder.Property(credential => credential.AuthenticationVersion).HasColumnName("authentication_version").IsRequired();
        builder.Property(credential => credential.MfaEnabled).HasColumnName("mfa_enabled").IsRequired();
        builder.Property(credential => credential.FailedLoginCount).HasColumnName("failed_login_count").IsRequired();
        builder.Property(credential => credential.LockoutLevel).HasColumnName("lockout_level").IsRequired();
        builder.Property(credential => credential.LockoutUntil).HasColumnName("lockout_until").HasColumnType("timestamp with time zone");
        builder.Property(credential => credential.LastLoginAt).HasColumnName("last_login_at").HasColumnType("timestamp with time zone");
        builder.Property(credential => credential.SuspendedAt).HasColumnName("suspended_at").HasColumnType("timestamp with time zone");
        builder.Property(credential => credential.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(credential => credential.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(credential => credential.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(credential => credential.EmployeeId).IsUnique().HasFilter("revoked_at IS NULL")
            .HasDatabaseName("ux_identity_employee_credentials_active_employee");
        builder.HasOne<Employee>().WithMany().HasForeignKey(credential => credential.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_employee_credentials_employee");
    }
}
