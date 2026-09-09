using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Configurations;

internal sealed class EmployeeCredentialConfiguration : IEntityTypeConfiguration<EmployeeCredential>
{
    public void Configure(EntityTypeBuilder<EmployeeCredential> builder)
    {
        builder.ToTable("identity_employee_credentials", table =>
            table.HasCheckConstraint("ck_identity_employee_credentials_hash", "btrim(password_hash) <> ''"));
        builder.HasKey(credential => credential.Id).HasName("pk_identity_employee_credentials");
        builder.Property(credential => credential.Id).HasColumnName("id");
        builder.Property(credential => credential.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(credential => credential.PasswordHash).HasColumnName("password_hash").HasMaxLength(500).IsRequired();
        builder.Property(credential => credential.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(credential => credential.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(credential => credential.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(credential => credential.EmployeeId).IsUnique().HasFilter("revoked_at IS NULL")
            .HasDatabaseName("ux_identity_employee_credentials_active_employee");
        builder.HasOne<Employee>().WithMany().HasForeignKey(credential => credential.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_employee_credentials_employee");
    }
}
