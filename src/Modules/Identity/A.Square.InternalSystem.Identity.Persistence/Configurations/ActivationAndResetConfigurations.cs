using A.Square.InternalSystem.Identity.Domain.Activation;
using A.Square.InternalSystem.Identity.Domain.Employees;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Identity.Domain.PasswordReset;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Persistence.Configurations;

internal sealed class EmployeeActivationConfiguration : IEntityTypeConfiguration<EmployeeActivation>
{
    public void Configure(EntityTypeBuilder<EmployeeActivation> builder)
    {
        builder.ToTable("identity_employee_activations");
        builder.HasKey(activation => activation.Id).HasName("pk_identity_employee_activations");
        builder.Property(activation => activation.Id).HasColumnName("id");
        builder.Property(activation => activation.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(activation => activation.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        builder.Property(activation => activation.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(activation => activation.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(activation => activation.ConsumedAt).HasColumnName("consumed_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(activation => activation.TokenHash).IsUnique().HasFilter("consumed_at IS NULL")
            .HasDatabaseName("ux_identity_employee_activations_active_token_hash");
        builder.HasOne<Employee>().WithMany().HasForeignKey(activation => activation.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_employee_activations_employee");
    }
}

internal sealed class MfaEnrollmentTokenConfiguration : IEntityTypeConfiguration<MfaEnrollmentToken>
{
    public void Configure(EntityTypeBuilder<MfaEnrollmentToken> builder)
    {
        builder.ToTable("identity_mfa_enrollment_tokens");
        builder.HasKey(token => token.Id).HasName("pk_identity_mfa_enrollment_tokens");
        builder.Property(token => token.Id).HasColumnName("id");
        builder.Property(token => token.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(token => token.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        builder.Property(token => token.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.ConsumedAt).HasColumnName("consumed_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(token => token.EmployeeId).HasDatabaseName("ix_identity_mfa_enrollment_tokens_employee_id");
        builder.HasIndex(token => token.TokenHash).IsUnique().HasFilter("consumed_at IS NULL")
            .HasDatabaseName("ux_identity_mfa_enrollment_tokens_active_token_hash");
        builder.HasOne<Employee>().WithMany().HasForeignKey(token => token.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_mfa_enrollment_tokens_employee");
    }
}

internal sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.ToTable("identity_password_reset_tokens");
        builder.HasKey(token => token.Id).HasName("pk_identity_password_reset_tokens");
        builder.Property(token => token.Id).HasColumnName("id");
        builder.Property(token => token.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(token => token.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        builder.Property(token => token.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.ConsumedAt).HasColumnName("consumed_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(token => token.TokenHash).IsUnique().HasFilter("consumed_at IS NULL")
            .HasDatabaseName("ux_identity_password_reset_tokens_active_token_hash");
        builder.HasOne<Employee>().WithMany().HasForeignKey(token => token.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_password_reset_tokens_employee");
    }
}
