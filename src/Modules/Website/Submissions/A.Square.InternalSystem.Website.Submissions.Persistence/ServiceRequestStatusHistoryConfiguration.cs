using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Submissions.Persistence;

public sealed class ServiceRequestStatusHistoryConfiguration
    : IEntityTypeConfiguration<ServiceRequestStatusHistory>
{
    public void Configure(EntityTypeBuilder<ServiceRequestStatusHistory> builder)
    {
        builder.ToTable("service_request_status_history", "internal");

        builder.HasKey(history => history.Id);

        builder.Property(history => history.Id)
            .HasColumnName("id");

        builder.Property(history => history.ServiceRequestId)
            .HasColumnName("service_request_id")
            .IsRequired();

        builder.Property(history => history.PreviousBusinessStatus)
            .HasColumnName("previous_business_status")
            .HasMaxLength(30)
            .IsRequired(false);

        builder.Property(history => history.NewBusinessStatus)
            .HasColumnName("new_business_status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(history => history.ChangedAt)
            .HasColumnName("changed_at")
            .IsRequired();

        builder.Property(history => history.ReviewerSubject)
            .HasColumnName("reviewer_subject")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(history => history.ReviewerDisplaySnapshot)
            .HasColumnName("reviewer_display_snapshot")
            .HasMaxLength(200)
            .IsRequired(false);

        builder.Property(history => history.Reason)
            .HasColumnName("reason")
            .IsRequired(false);

        builder.Property(history => history.CorrelationId)
            .HasColumnName("correlation_id")
            .HasMaxLength(100)
            .IsRequired(false);

        builder.HasOne<ServiceRequest>()
            .WithMany()
            .HasForeignKey(history => history.ServiceRequestId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(history => history.ServiceRequestId)
            .HasDatabaseName("ix_service_request_status_history_service_request_id");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_service_request_status_history_previous_business_status",
                "previous_business_status IS NULL OR previous_business_status IN ('Submitted', 'Assigned', 'InReview', 'NeedsInformation', 'Accepted', 'Rejected', 'Closed')");
            table.HasCheckConstraint(
                "ck_service_request_status_history_new_business_status",
                "new_business_status IN ('Submitted', 'Assigned', 'InReview', 'NeedsInformation', 'Accepted', 'Rejected', 'Closed')");
        });
    }
}
