using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Submissions.Persistence;

public sealed class CareerApplicationStatusHistoryConfiguration
    : IEntityTypeConfiguration<CareerApplicationStatusHistory>
{
    public void Configure(EntityTypeBuilder<CareerApplicationStatusHistory> builder)
    {
        builder.ToTable("career_application_status_history", "internal");

        builder.HasKey(history => history.Id);

        builder.Property(history => history.Id)
            .HasColumnName("id");

        builder.Property(history => history.CareerApplicationId)
            .HasColumnName("career_application_id")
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

        builder.HasOne<CareerApplication>()
            .WithMany()
            .HasForeignKey(history => history.CareerApplicationId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(history => history.CareerApplicationId)
            .HasDatabaseName("ix_career_application_status_history_career_application_id");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_career_application_status_history_previous_business_status",
                "previous_business_status IS NULL OR previous_business_status IN ('Submitted', 'UnderReview', 'Shortlisted', 'Accepted', 'Rejected')");
            table.HasCheckConstraint(
                "ck_career_application_status_history_new_business_status",
                "new_business_status IN ('Submitted', 'UnderReview', 'Shortlisted', 'Accepted', 'Rejected')");
        });
    }
}
