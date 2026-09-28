using A.Square.InternalSystem.Identity.Domain.CmsAccess;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Persistence.Configurations;

internal sealed class CmsOpeningTokenConfiguration : IEntityTypeConfiguration<CmsOpeningToken>
{
    public void Configure(EntityTypeBuilder<CmsOpeningToken> builder)
    {
        builder.ToTable("identity_cms_opening_tokens", table =>
        {
            table.HasCheckConstraint("ck_identity_cms_opening_tokens_period", "expires_at > issued_at");
            table.HasCheckConstraint(
                "ck_identity_cms_opening_tokens_used_within_life",
                "used_at IS NULL OR (used_at >= issued_at AND used_at <= expires_at)");
        });
        builder.HasKey(token => token.Id).HasName("pk_identity_cms_opening_tokens");
        builder.Property(token => token.Id).HasColumnName("id");
        builder.Property(token => token.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        builder.Property(token => token.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(token => token.IssuedAt).HasColumnName("issued_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.IssuedIp).HasColumnName("issued_ip").HasMaxLength(45);
        builder.Property(token => token.UsedAt).HasColumnName("used_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(token => token.TokenHash).IsUnique().HasDatabaseName("ux_identity_cms_opening_tokens_token_hash");
        builder.HasIndex(token => new { token.EmployeeId, token.IssuedAt })
            .HasDatabaseName("ix_identity_cms_opening_tokens_employee_issued_at");
        builder.HasOne<Employee>().WithMany().HasForeignKey(token => token.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_cms_opening_tokens_employee");
    }
}

internal sealed class CmsAccessAuditEntryConfiguration : IEntityTypeConfiguration<CmsAccessAuditEntry>
{
    public void Configure(EntityTypeBuilder<CmsAccessAuditEntry> builder)
    {
        builder.ToTable("identity_cms_access_audit_log", table =>
        {
            table.HasCheckConstraint(
                "ck_identity_cms_access_audit_log_outcome",
                "(outcome = 'Success' AND failure_reason IS NULL AND employee_id IS NOT NULL) "
                + "OR (outcome = 'Failure' AND failure_reason IN ('not_found', 'expired', 'already_used'))");
        });
        builder.HasKey(entry => entry.Id).HasName("pk_identity_cms_access_audit_log");
        builder.Property(entry => entry.Id).HasColumnName("id");
        builder.Property(entry => entry.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entry => entry.Outcome).HasColumnName("outcome").HasMaxLength(16).IsRequired();
        builder.Property(entry => entry.EmployeeId).HasColumnName("employee_id");
        builder.Property(entry => entry.TokenHashPrefix).HasColumnName("token_hash_prefix").HasMaxLength(8).IsRequired();
        builder.Property(entry => entry.SourceIp).HasColumnName("source_ip").HasMaxLength(45);
        builder.Property(entry => entry.CallerIp).HasColumnName("caller_ip").HasMaxLength(45);
        builder.Property(entry => entry.FailureReason).HasColumnName("failure_reason").HasMaxLength(16);
        builder.HasIndex(entry => entry.OccurredAt).HasDatabaseName("ix_identity_cms_access_audit_log_occurred_at");
        builder.HasOne<Employee>().WithMany().HasForeignKey(entry => entry.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_cms_access_audit_log_employee");
    }
}
