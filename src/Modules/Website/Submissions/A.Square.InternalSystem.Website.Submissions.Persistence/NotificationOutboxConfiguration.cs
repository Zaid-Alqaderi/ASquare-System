using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Submissions.Persistence;

public sealed class NotificationOutboxConfiguration : IEntityTypeConfiguration<NotificationOutbox>
{
    public void Configure(EntityTypeBuilder<NotificationOutbox> builder)
    {
        builder.ToTable("notification_outbox", "internal");

        builder.HasKey(entry => entry.Id);

        builder.Property(entry => entry.Id)
            .HasColumnName("id");

        builder.Property(entry => entry.NotificationType)
            .HasColumnName("notification_type")
            .HasMaxLength(60)
            .IsRequired();

        builder.Property(entry => entry.Recipient)
            .HasColumnName("recipient")
            .HasMaxLength(254)
            .IsRequired();

        builder.Property(entry => entry.AggregateType)
            .HasColumnName("aggregate_type")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(entry => entry.AggregateId)
            .HasColumnName("aggregate_id")
            .IsRequired();

        builder.Property(entry => entry.PayloadJson)
            .HasColumnName("payload_json")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(entry => entry.Status)
            .HasColumnName("status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(entry => entry.AttemptCount)
            .HasColumnName("attempt_count")
            .IsRequired();

        builder.Property(entry => entry.NextAttemptAt)
            .HasColumnName("next_attempt_at")
            .IsRequired();

        builder.Property(entry => entry.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(entry => entry.SentAt)
            .HasColumnName("sent_at")
            .IsRequired(false);

        builder.Property(entry => entry.ClaimedAt)
            .HasColumnName("claimed_at")
            .IsRequired(false);

        builder.Property(entry => entry.LastError)
            .HasColumnName("last_error")
            .IsRequired(false);

        builder.HasIndex(entry => new
        {
            entry.Status,
            entry.NextAttemptAt,
        })
            .HasDatabaseName("ix_notification_outbox_status_next_attempt_at");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_notification_outbox_attempt_count_nonnegative",
                "attempt_count >= 0");
            table.HasCheckConstraint(
                "ck_notification_outbox_aggregate_type",
                "aggregate_type IN ('CareerApplication', 'ServiceRequest', 'MeetingBooking', 'ChatMessage', 'ChatMembership')");
            table.HasCheckConstraint(
                "ck_notification_outbox_status",
                "status IN ('Pending', 'Processing', 'Sent', 'Failed', 'DeadLetter')");
        });
    }
}
