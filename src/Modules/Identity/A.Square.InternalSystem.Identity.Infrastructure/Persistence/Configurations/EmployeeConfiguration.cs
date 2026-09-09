using A.Square.InternalSystem.Identity.Domain.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Configurations;

internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("identity_employees", table =>
        {
            table.HasCheckConstraint(
                "ck_identity_employees_status",
                "status IN ('Pending', 'Active', 'Suspended', 'Locked', 'Disabled', 'Offboarded')");
            table.HasCheckConstraint(
                "ck_identity_employees_email_normalized",
                "btrim(email) <> '' AND normalized_email = upper(btrim(email))");
            table.HasCheckConstraint(
                "ck_identity_employees_authentication_version",
                "authentication_version >= 1");
        });
        builder.HasKey(employee => employee.Id).HasName("pk_identity_employees");
        builder.Property(employee => employee.Id).HasColumnName("id");
        builder.Property(employee => employee.Email).HasColumnName("email").HasMaxLength(320).IsRequired();
        builder.Property(employee => employee.NormalizedEmail).HasColumnName("normalized_email").HasMaxLength(320).IsRequired();
        builder.Property(employee => employee.FirstName).HasColumnName("first_name").HasMaxLength(100).IsRequired();
        builder.Property(employee => employee.LastName).HasColumnName("last_name").HasMaxLength(100).IsRequired();
        builder.Property(employee => employee.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(employee => employee.DepartmentId).HasColumnName("department_id");
        builder.Property(employee => employee.AuthenticationVersion).HasColumnName("authentication_version").IsRequired();
        builder.Property(employee => employee.MfaEnabled).HasColumnName("mfa_enabled").IsRequired();
        builder.Property(employee => employee.FailedLoginCount).HasColumnName("failed_login_count").IsRequired();
        builder.Property(employee => employee.LockoutLevel).HasColumnName("lockout_level").IsRequired();
        builder.Property(employee => employee.LockoutUntil).HasColumnName("lockout_until").HasColumnType("timestamp with time zone");
        builder.Property(employee => employee.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(employee => employee.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(employee => employee.LastLoginAt).HasColumnName("last_login_at").HasColumnType("timestamp with time zone");
        builder.Property(employee => employee.OffboardedAt).HasColumnName("offboarded_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(employee => employee.NormalizedEmail).IsUnique().HasDatabaseName("ux_identity_employees_normalized_email");
        builder.HasIndex(employee => employee.Status).HasDatabaseName("ix_identity_employees_status");
    }
}
