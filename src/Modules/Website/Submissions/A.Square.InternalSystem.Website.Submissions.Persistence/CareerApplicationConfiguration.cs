using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Submissions.Persistence;

public sealed class CareerApplicationConfiguration : IEntityTypeConfiguration<CareerApplication>
{
    public void Configure(EntityTypeBuilder<CareerApplication> builder)
    {
        builder.ToTable("career_applications", "internal");

        builder.HasKey(application => application.Id);

        builder.Property(application => application.Id)
            .HasColumnName("id");

        builder.Property(application => application.ReferenceCode)
            .HasColumnName("reference_code")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(application => application.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .IsRequired();

        builder.Property(application => application.RequestFingerprint)
            .HasColumnName("request_fingerprint")
            .HasMaxLength(64)
            .IsFixedLength()
            .IsRequired();

        builder.Property(application => application.OpportunityId)
            .HasColumnName("opportunity_id")
            .IsRequired();

        builder.Property(application => application.ApplicantName)
            .HasColumnName("applicant_name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(application => application.Email)
            .HasColumnName("email")
            .HasMaxLength(254)
            .IsRequired();

        builder.Property(application => application.Phone)
            .HasColumnName("phone")
            .HasMaxLength(32)
            .IsRequired(false);

        builder.Property(application => application.CoverNote)
            .HasColumnName("cover_note")
            .IsRequired(false);

        builder.Property(application => application.SecurityStatus)
            .HasColumnName("security_status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(application => application.BusinessStatus)
            .HasColumnName("business_status")
            .HasMaxLength(30)
            .IsRequired(false);

        builder.Property(application => application.WorkflowVersion)
            .HasColumnName("workflow_version")
            .IsRequired();

        builder.Property(application => application.PrivacyConsentAt)
            .HasColumnName("privacy_consent_at")
            .IsRequired();

        builder.Property(application => application.PrivacyPolicyVersion)
            .HasColumnName("privacy_policy_version")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(application => application.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasOne<CareerOpportunity>()
            .WithMany()
            .HasForeignKey(application => application.OpportunityId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(application => application.ReferenceCode)
            .IsUnique()
            .HasDatabaseName("ix_career_applications_reference_code");

        builder.HasIndex(application => application.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName("ix_career_applications_idempotency_key");

        builder.HasIndex(application => new
        {
            application.BusinessStatus,
            application.CreatedAt,
        })
            .HasDatabaseName("ix_career_applications_business_status_created_at");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_career_applications_reference_code",
                $"reference_code ~ '{SubmissionReferenceCodes.DatabaseCheckPattern}'");
            table.HasCheckConstraint(
                "ck_career_applications_security_status",
                "security_status IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
            table.HasCheckConstraint(
                "ck_career_applications_business_status",
                "business_status IS NULL OR business_status IN ('Submitted', 'UnderReview', 'Shortlisted', 'Accepted', 'Rejected')");
            table.HasCheckConstraint(
                "ck_career_applications_security_business_coupling",
                "(security_status = 'Clean' AND business_status IS NOT NULL) OR (security_status <> 'Clean' AND business_status IS NULL)");
        });
    }
}
