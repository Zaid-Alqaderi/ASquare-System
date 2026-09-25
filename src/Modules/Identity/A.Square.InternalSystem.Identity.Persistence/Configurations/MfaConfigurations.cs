using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Persistence.Configurations;

internal sealed class MfaEnrollmentConfiguration : IEntityTypeConfiguration<MfaEnrollment>
{
    public void Configure(EntityTypeBuilder<MfaEnrollment> builder)
    {
        builder.ToTable("identity_mfa_enrollments");
        builder.HasKey(enrollment => enrollment.Id).HasName("pk_identity_mfa_enrollments");
        builder.Property(enrollment => enrollment.Id).HasColumnName("id");
        builder.Property(enrollment => enrollment.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(enrollment => enrollment.MethodType).HasColumnName("method_type").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(enrollment => enrollment.ProtectedSecret).HasColumnName("protected_secret").HasMaxLength(500).IsRequired();
        builder.Property(enrollment => enrollment.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(enrollment => enrollment.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(enrollment => enrollment.ConfirmedAt).HasColumnName("confirmed_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(enrollment => new { enrollment.EmployeeId, enrollment.ConfirmedAt })
            .HasDatabaseName("ix_identity_mfa_enrollments_employee_confirmed_at");
        builder.HasOne<Employee>().WithMany().HasForeignKey(enrollment => enrollment.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_mfa_enrollments_employee");
    }
}

internal sealed class MfaMethodConfiguration : IEntityTypeConfiguration<MfaMethod>
{
    public void Configure(EntityTypeBuilder<MfaMethod> builder)
    {
        builder.ToTable("identity_mfa_methods");
        builder.HasKey(method => method.Id).HasName("pk_identity_mfa_methods");
        builder.Property(method => method.Id).HasColumnName("id");
        builder.Property(method => method.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(method => method.MethodType).HasColumnName("method_type").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(method => method.ProtectedSecret).HasColumnName("protected_secret").HasMaxLength(500).IsRequired();
        builder.Property(method => method.IsVerified).HasColumnName("is_verified").IsRequired();
        builder.Property(method => method.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(method => method.VerifiedAt).HasColumnName("verified_at").HasColumnType("timestamp with time zone");
        builder.Property(method => method.DisabledAt).HasColumnName("disabled_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(method => method.EmployeeId).IsUnique()
            .HasFilter("is_verified = TRUE AND disabled_at IS NULL")
            .HasDatabaseName("ux_identity_mfa_methods_active_employee");
        builder.HasOne<Employee>().WithMany().HasForeignKey(method => method.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_mfa_methods_employee");
    }
}

internal sealed class RecoveryCodeConfiguration : IEntityTypeConfiguration<RecoveryCode>
{
    public void Configure(EntityTypeBuilder<RecoveryCode> builder)
    {
        builder.ToTable("identity_recovery_codes");
        builder.HasKey(code => code.Id).HasName("pk_identity_recovery_codes");
        builder.Property(code => code.Id).HasColumnName("id");
        builder.Property(code => code.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(code => code.CodeHash).HasColumnName("code_hash").HasMaxLength(128).IsRequired();
        builder.Property(code => code.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(code => code.UsedAt).HasColumnName("used_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(code => new { code.EmployeeId, code.CodeHash }).IsUnique()
            .HasDatabaseName("ux_identity_recovery_codes_employee_code_hash");
        builder.HasOne<Employee>().WithMany().HasForeignKey(code => code.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_recovery_codes_employee");
    }
}

internal sealed class MfaChallengeConfiguration : IEntityTypeConfiguration<MfaChallenge>
{
    public void Configure(EntityTypeBuilder<MfaChallenge> builder)
    {
        builder.ToTable("identity_mfa_challenges");
        builder.HasKey(challenge => challenge.Id).HasName("pk_identity_mfa_challenges");
        builder.Property(challenge => challenge.Id).HasColumnName("id");
        builder.Property(challenge => challenge.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(challenge => challenge.EnrollmentId).HasColumnName("enrollment_id");
        builder.Property(challenge => challenge.Purpose).HasColumnName("purpose").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(challenge => challenge.FailedAttemptCount).HasColumnName("failed_attempt_count").IsRequired();
        builder.Property(challenge => challenge.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(challenge => challenge.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(challenge => challenge.CompletedAt).HasColumnName("completed_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(challenge => new { challenge.EmployeeId, challenge.CompletedAt, challenge.ExpiresAt })
            .HasDatabaseName("ix_identity_mfa_challenges_employee_completion");
        builder.HasOne<Employee>().WithMany().HasForeignKey(challenge => challenge.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_mfa_challenges_employee");
        builder.HasOne<MfaEnrollment>().WithMany().HasForeignKey(challenge => challenge.EnrollmentId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_mfa_challenges_enrollment");
    }
}

internal sealed class MfaPendingProofTokenConfiguration : IEntityTypeConfiguration<MfaPendingProofToken>
{
    public void Configure(EntityTypeBuilder<MfaPendingProofToken> builder)
    {
        builder.ToTable("identity_mfa_pending_proof_tokens");
        builder.HasKey(token => token.Id).HasName("pk_identity_mfa_pending_proof_tokens");
        builder.Property(token => token.Id).HasColumnName("id");
        builder.Property(token => token.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(token => token.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        builder.Property(token => token.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.ConsumedAt).HasColumnName("consumed_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(token => token.TokenHash).IsUnique()
            .HasDatabaseName("ux_identity_mfa_pending_proof_tokens_token_hash");
        builder.HasIndex(token => new { token.EmployeeId, token.ConsumedAt })
            .HasDatabaseName("ix_identity_mfa_pending_proof_tokens_employee_consumed_at");
        builder.HasOne<Employee>().WithMany().HasForeignKey(token => token.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_mfa_pending_proof_tokens_employee");
    }
}
