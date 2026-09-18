using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Submissions.Persistence;

public sealed class MeetingBookingConfiguration : IEntityTypeConfiguration<MeetingBooking>
{
    public void Configure(EntityTypeBuilder<MeetingBooking> builder)
    {
        builder.ToTable("meeting_bookings", "internal");

        builder.HasKey(booking => booking.Id);

        builder.Property(booking => booking.Id)
            .HasColumnName("id");

        builder.Property(booking => booking.ReferenceCode)
            .HasColumnName("reference_code")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(booking => booking.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .IsRequired();

        builder.Property(booking => booking.RequestFingerprint)
            .HasColumnName("request_fingerprint")
            .HasMaxLength(64)
            .IsFixedLength()
            .IsRequired();

        builder.Property(booking => booking.RequesterName)
            .HasColumnName("requester_name")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(booking => booking.Email)
            .HasColumnName("email")
            .HasMaxLength(254)
            .IsRequired();

        builder.Property(booking => booking.Topic)
            .HasColumnName("topic")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(booking => booking.Notes)
            .HasColumnName("notes")
            .IsRequired(false);

        builder.Property(booking => booking.MeetingTypeId)
            .HasColumnName("meeting_type_id")
            .IsRequired();

        builder.Property(booking => booking.ServiceRequestId)
            .HasColumnName("service_request_id")
            .IsRequired(false);

        builder.Property(booking => booking.DurationMinutes)
            .HasColumnName("duration_minutes")
            .IsRequired();

        builder.Property(booking => booking.ScheduledDate)
            .HasColumnName("scheduled_date")
            .IsRequired();

        builder.Property(booking => booking.StartTime)
            .HasColumnName("start_time")
            .IsRequired();

        builder.Property(booking => booking.SecurityStatus)
            .HasColumnName("security_status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(booking => booking.BusinessStatus)
            .HasColumnName("business_status")
            .HasMaxLength(30)
            .IsRequired(false);

        builder.Property(booking => booking.PrivacyConsentAt)
            .HasColumnName("privacy_consent_at")
            .IsRequired();

        builder.Property(booking => booking.PrivacyPolicyVersion)
            .HasColumnName("privacy_policy_version")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(booking => booking.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasOne<MeetingType>()
            .WithMany()
            .HasForeignKey(booking => booking.MeetingTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ServiceRequest>()
            .WithMany()
            .HasForeignKey(booking => booking.ServiceRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(booking => booking.ReferenceCode)
            .IsUnique()
            .HasDatabaseName("ix_meeting_bookings_reference_code");

        builder.HasIndex(booking => booking.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName("ix_meeting_bookings_idempotency_key");

        builder.HasIndex(booking => booking.ServiceRequestId)
            .IsUnique()
            .HasDatabaseName("ux_meeting_bookings_service_request_id")
            .HasFilter("service_request_id IS NOT NULL");

        builder.HasIndex(booking => booking.MeetingTypeId)
            .HasDatabaseName("ix_meeting_bookings_meeting_type_id");

        builder.HasIndex(booking => new
            {
                booking.BusinessStatus,
                booking.CreatedAt,
            })
            .HasDatabaseName("ix_meeting_bookings_business_status_created_at");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_meeting_bookings_reference_code",
                $"reference_code ~ '{SubmissionReferenceCodes.DatabaseCheckPattern}'");
            table.HasCheckConstraint(
                "ck_meeting_bookings_security_status",
                "security_status IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
            table.HasCheckConstraint(
                "ck_meeting_bookings_business_status",
                "business_status IS NULL OR business_status IN ('Submitted', 'Confirmed', 'Rescheduled', 'Cancelled', 'Completed')");
            table.HasCheckConstraint(
                "ck_meeting_bookings_security_business_coupling",
                "(security_status = 'Clean' AND business_status IS NOT NULL) OR (security_status <> 'Clean' AND business_status IS NULL)");
            table.HasCheckConstraint(
                "ck_meeting_bookings_duration_minutes",
                "duration_minutes IN (30, 60)");
        });
    }
}
