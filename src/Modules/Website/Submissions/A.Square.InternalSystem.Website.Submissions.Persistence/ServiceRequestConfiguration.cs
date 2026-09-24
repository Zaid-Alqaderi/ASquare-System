using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Submissions.Persistence;

public sealed class ServiceRequestConfiguration : IEntityTypeConfiguration<ServiceRequest>
{
    public void Configure(EntityTypeBuilder<ServiceRequest> builder)
    {
        builder.ToTable("service_requests", "internal");

        builder.HasKey(request => request.Id);

        builder.Property(request => request.Id)
            .HasColumnName("id");

        builder.Property(request => request.ReferenceCode)
            .HasColumnName("reference_code")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(request => request.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .IsRequired();

        builder.Property(request => request.RequestFingerprint)
            .HasColumnName("request_fingerprint")
            .HasMaxLength(64)
            .IsFixedLength()
            .IsRequired();

        builder.Property(request => request.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(request => request.ServiceId)
            .HasColumnName("service_id")
            .IsRequired(false);

        builder.Property(request => request.RequesterName)
            .HasColumnName("requester_name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(request => request.Email)
            .HasColumnName("email")
            .HasMaxLength(254)
            .IsRequired();

        builder.Property(request => request.Phone)
            .HasColumnName("phone")
            .HasMaxLength(32)
            .IsRequired(false);

        builder.Property(request => request.Organization)
            .HasColumnName("organization")
            .HasMaxLength(150)
            .IsRequired(false);

        builder.Property(request => request.RequestTitle)
            .HasColumnName("request_title")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(request => request.DetailedDescription)
            .HasColumnName("detailed_description")
            .IsRequired();

        builder.Property(request => request.PreferredTimeline)
            .HasColumnName("preferred_timeline")
            .HasMaxLength(200)
            .IsRequired(false);

        builder.Property(request => request.BudgetRange)
            .HasColumnName("budget_range")
            .HasMaxLength(100)
            .IsRequired(false);

        builder.Property(request => request.SecurityStatus)
            .HasColumnName("security_status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(request => request.BusinessStatus)
            .HasColumnName("business_status")
            .HasMaxLength(30)
            .IsRequired(false);

        builder.Property(request => request.WorkflowVersion)
            .HasColumnName("workflow_version")
            .IsRequired();

        builder.Property(request => request.PrivacyConsentAt)
            .HasColumnName("privacy_consent_at")
            .IsRequired();

        builder.Property(request => request.PrivacyPolicyVersion)
            .HasColumnName("privacy_policy_version")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(request => request.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasOne<Department>()
            .WithMany()
            .HasForeignKey(request => request.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasOne<Service>()
            .WithMany()
            .HasForeignKey(request => new { request.ServiceId, request.DepartmentId })
            .HasPrincipalKey(service => new { service.Id, service.DepartmentId })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        builder.HasIndex(request => request.ReferenceCode)
            .IsUnique()
            .HasDatabaseName("ix_service_requests_reference_code");

        builder.HasIndex(request => request.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName("ix_service_requests_idempotency_key");

        builder.HasIndex(request => new
        {
            request.BusinessStatus,
            request.CreatedAt,
        })
            .HasDatabaseName("ix_service_requests_business_status_created_at");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_service_requests_reference_code",
                $"reference_code ~ '{SubmissionReferenceCodes.DatabaseCheckPattern}'");
            table.HasCheckConstraint(
                "ck_service_requests_security_status",
                "security_status IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
            table.HasCheckConstraint(
                "ck_service_requests_business_status",
                "business_status IS NULL OR business_status IN ('Submitted', 'Assigned', 'InReview', 'NeedsInformation', 'Accepted', 'Rejected', 'Closed')");
            table.HasCheckConstraint(
                "ck_service_requests_security_business_coupling",
                "(security_status = 'Clean' AND business_status IS NOT NULL) OR (security_status <> 'Clean' AND business_status IS NULL)");
        });
    }
}
