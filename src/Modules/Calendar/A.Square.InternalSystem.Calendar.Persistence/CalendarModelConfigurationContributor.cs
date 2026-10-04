using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Calendar.Persistence;

public sealed class CalendarModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureCalendarEntries(modelBuilder.Entity<CalendarEntry>());
        ConfigureCalendarEntryParticipants(modelBuilder.Entity<CalendarEntryParticipant>());
        ConfigureCalendarExternalParticipants(modelBuilder.Entity<CalendarExternalParticipant>());
    }

    private static void ConfigureCalendarEntries(EntityTypeBuilder<CalendarEntry> entity)
    {
        entity.ToTable("calendar_entries", table =>
        {
            table.HasCheckConstraint(
                "ck_calendar_entries_entry_type",
                """
                entry_type IS NOT NULL
                AND entry_type IN (
                  'DepartmentMeeting',
                  'EventDate',
                  'Project',
                  'ClientMeeting',
                  'OnSiteMeeting'
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_status",
                """
                status IS NOT NULL
                AND status IN ('Scheduled', 'Cancelled', 'Archived')
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_location_type",
                """
                location_type IS NOT NULL
                AND location_type IN ('Physical', 'Online', 'Hybrid', 'Unspecified')
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_project_scope",
                """
                (
                  entry_type = 'Project'
                  AND project_scope IS NOT NULL
                  AND project_scope IN ('Department', 'CompanyWide')
                )
                OR
                (
                  entry_type IS DISTINCT FROM 'Project'
                  AND project_scope IS NULL
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_department_rules",
                """
                (
                  entry_type = 'DepartmentMeeting'
                  AND department_id IS NOT NULL
                )
                OR
                (
                  entry_type = 'EventDate'
                  AND department_id IS NOT NULL
                  AND department_id = '10000000-0000-0000-0000-000000000003'::uuid
                )
                OR
                (
                  entry_type = 'Project'
                  AND project_scope = 'Department'
                  AND department_id IS NOT NULL
                )
                OR
                (
                  entry_type = 'Project'
                  AND project_scope = 'CompanyWide'
                  AND department_id IS NULL
                )
                OR
                (
                  entry_type = 'ClientMeeting'
                  AND department_id IS NULL
                )
                OR
                (
                  entry_type = 'OnSiteMeeting'
                  AND department_id IS NULL
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_client_snapshot",
                """
                (
                  entry_type = 'ClientMeeting'
                  AND client_name_snapshot IS NOT NULL
                  AND client_name_snapshot = btrim(client_name_snapshot, E' \t\n\r')
                  AND char_length(client_name_snapshot) BETWEEN 1 AND 200
                )
                OR
                (
                  entry_type IS DISTINCT FROM 'ClientMeeting'
                  AND client_name_snapshot IS NULL
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_project_forced_shape",
                """
                entry_type IS DISTINCT FROM 'Project'
                OR
                (
                  entry_type = 'Project'
                  AND is_all_day IS NOT NULL
                  AND is_all_day = true
                  AND start_date IS NOT NULL
                  AND end_date IS NOT NULL
                  AND starts_at IS NULL
                  AND ends_at IS NULL
                  AND time_zone_id IS NULL
                  AND location_type = 'Unspecified'
                  AND location_text IS NULL
                  AND online_meeting_url IS NULL
                  AND client_name_snapshot IS NULL
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_all_day_xor_timed",
                """
                (
                  is_all_day IS NOT NULL
                  AND is_all_day = true
                  AND start_date IS NOT NULL
                  AND end_date IS NOT NULL
                  AND starts_at IS NULL
                  AND ends_at IS NULL
                  AND time_zone_id IS NULL
                )
                OR
                (
                  is_all_day IS NOT NULL
                  AND is_all_day = false
                  AND entry_type IS DISTINCT FROM 'Project'
                  AND start_date IS NULL
                  AND end_date IS NULL
                  AND starts_at IS NOT NULL
                  AND ends_at IS NOT NULL
                  AND time_zone_id IS NOT NULL
                  AND time_zone_id = btrim(time_zone_id, E' \t\n\r')
                  AND char_length(time_zone_id) BETWEEN 1 AND 64
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_date_order",
                """
                start_date IS NULL
                OR end_date IS NULL
                OR end_date >= start_date
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_time_order",
                """
                starts_at IS NULL
                OR ends_at IS NULL
                OR ends_at > starts_at
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_title_canonical",
                """
                title IS NOT NULL
                AND title = btrim(title, E' \t\n\r')
                AND char_length(title) BETWEEN 1 AND 200
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_description_canonical",
                """
                description IS NULL
                OR
                (
                  description = btrim(description, E' \t\n\r')
                  AND char_length(description) BETWEEN 1 AND 4000
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_client_name_canonical",
                """
                client_name_snapshot IS NULL
                OR
                (
                  client_name_snapshot = btrim(client_name_snapshot, E' \t\n\r')
                  AND char_length(client_name_snapshot) BETWEEN 1 AND 200
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_time_zone_canonical",
                """
                time_zone_id IS NULL
                OR
                (
                  time_zone_id = btrim(time_zone_id, E' \t\n\r')
                  AND char_length(time_zone_id) BETWEEN 1 AND 64
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_location_text_canonical",
                """
                location_text IS NULL
                OR
                (
                  location_text = btrim(location_text, E' \t\n\r')
                  AND char_length(location_text) BETWEEN 1 AND 500
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_online_url_canonical",
                """
                online_meeting_url IS NULL
                OR
                (
                  online_meeting_url = btrim(online_meeting_url, E' \t\n\r')
                  AND char_length(online_meeting_url) BETWEEN 1 AND 2000
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_location_fields",
                """
                (
                  location_type = 'Physical'
                  AND location_text IS NOT NULL
                  AND location_text = btrim(location_text, E' \t\n\r')
                  AND char_length(location_text) BETWEEN 1 AND 500
                  AND online_meeting_url IS NULL
                )
                OR
                (
                  location_type = 'Online'
                  AND online_meeting_url IS NOT NULL
                  AND online_meeting_url = btrim(online_meeting_url, E' \t\n\r')
                  AND char_length(online_meeting_url) BETWEEN 1 AND 2000
                  AND location_text IS NULL
                )
                OR
                (
                  location_type = 'Hybrid'
                  AND location_text IS NOT NULL
                  AND location_text = btrim(location_text, E' \t\n\r')
                  AND char_length(location_text) BETWEEN 1 AND 500
                  AND online_meeting_url IS NOT NULL
                  AND online_meeting_url = btrim(online_meeting_url, E' \t\n\r')
                  AND char_length(online_meeting_url) BETWEEN 1 AND 2000
                )
                OR
                (
                  location_type = 'Unspecified'
                  AND location_text IS NULL
                  AND online_meeting_url IS NULL
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_cancel_pair",
                """
                (
                  cancelled_by_employee_id IS NULL
                  AND cancelled_at IS NULL
                )
                OR
                (
                  cancelled_by_employee_id IS NOT NULL
                  AND cancelled_at IS NOT NULL
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_archive_pair",
                """
                (
                  archived_by_employee_id IS NULL
                  AND archived_at IS NULL
                )
                OR
                (
                  archived_by_employee_id IS NOT NULL
                  AND archived_at IS NOT NULL
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_status_attribution",
                """
                (
                  status = 'Scheduled'
                  AND cancelled_by_employee_id IS NULL
                  AND cancelled_at IS NULL
                  AND archived_by_employee_id IS NULL
                  AND archived_at IS NULL
                )
                OR
                (
                  status = 'Cancelled'
                  AND cancelled_by_employee_id IS NOT NULL
                  AND cancelled_at IS NOT NULL
                  AND archived_by_employee_id IS NULL
                  AND archived_at IS NULL
                )
                OR
                (
                  status = 'Archived'
                  AND archived_by_employee_id IS NOT NULL
                  AND archived_at IS NOT NULL
                  AND (
                    (
                      cancelled_by_employee_id IS NULL
                      AND cancelled_at IS NULL
                    )
                    OR
                    (
                      cancelled_by_employee_id IS NOT NULL
                      AND cancelled_at IS NOT NULL
                    )
                  )
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_entries_timestamp_chronology",
                """
                created_at IS NOT NULL
                AND updated_at IS NOT NULL
                AND updated_at >= created_at
                AND (
                  cancelled_at IS NULL
                  OR cancelled_at >= created_at
                )
                AND (
                  archived_at IS NULL
                  OR archived_at >= created_at
                )
                AND (
                  cancelled_at IS NULL
                  OR archived_at IS NULL
                  OR archived_at >= cancelled_at
                )
                AND (
                  cancelled_at IS NULL
                  OR updated_at >= cancelled_at
                )
                AND (
                  archived_at IS NULL
                  OR updated_at >= archived_at
                )
                """);
        });

        entity.HasKey(x => x.Id).HasName("pk_calendar_entries");
        entity.Property(x => x.EntryType).HasMaxLength(32).IsRequired();
        entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(4000);
        entity.Property(x => x.ProjectScope).HasMaxLength(32);
        entity.Property(x => x.ClientNameSnapshot).HasMaxLength(200);
        entity.Property(x => x.TimeZoneId).HasMaxLength(64);
        entity.Property(x => x.LocationType).HasMaxLength(32).IsRequired();
        entity.Property(x => x.LocationText).HasMaxLength(500);
        entity.Property(x => x.OnlineMeetingUrl).HasMaxLength(2000);
        entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
        entity.Property(x => x.CreatedByEmployeeId).IsRequired();
        entity.Property(x => x.CreatedAt).IsRequired();
        entity.Property(x => x.UpdatedAt).IsRequired();
        entity.Property(x => x.RowVersion).IsConcurrencyToken().IsRequired();

        entity.HasIndex(x => new { x.EntryType, x.Status, x.Id })
            .HasDatabaseName("ix_calendar_entries_visibility_type_status");

        entity.HasIndex(x => new { x.StartDate, x.EndDate })
            .HasFilter("is_all_day = true")
            .HasDatabaseName("ix_calendar_entries_all_day_range");

        entity.HasIndex(x => new { x.StartsAt, x.EndsAt })
            .HasFilter("is_all_day = false")
            .HasDatabaseName("ix_calendar_entries_timed_range");

        entity.HasIndex(x => new { x.DepartmentId, x.StartDate, x.EndDate })
            .HasFilter("department_id IS NOT NULL AND is_all_day = true")
            .HasDatabaseName("ix_calendar_entries_department_all_day");

        entity.HasIndex(x => new { x.DepartmentId, x.StartsAt, x.EndsAt })
            .HasFilter("department_id IS NOT NULL AND is_all_day = false")
            .HasDatabaseName("ix_calendar_entries_department_timed");

        entity.HasIndex(x => new { x.ProjectScope, x.DepartmentId, x.Status })
            .HasFilter("entry_type = 'Project'")
            .HasDatabaseName("ix_calendar_entries_project_scope");

        entity.HasIndex(x => x.CreatedByEmployeeId)
            .HasFilter("entry_type = 'ClientMeeting'")
            .HasDatabaseName("ix_calendar_entries_creator_client");
    }

    private static void ConfigureCalendarEntryParticipants(EntityTypeBuilder<CalendarEntryParticipant> entity)
    {
        entity.ToTable("calendar_entry_participants", table =>
        {
            table.HasCheckConstraint(
                "ck_calendar_entry_participants_role",
                """
                participant_role IS NOT NULL
                AND participant_role IN ('Organizer', 'Attendee')
                """);

            table.HasCheckConstraint(
                "ck_calendar_entry_participants_removal_chronology",
                """
                removed_at IS NULL
                OR
                (
                  removed_at IS NOT NULL
                  AND added_at IS NOT NULL
                  AND removed_at >= added_at
                )
                """);
        });

        entity.HasKey(x => x.Id).HasName("pk_calendar_entry_participants");
        entity.Property(x => x.ParticipantRole).HasMaxLength(32).IsRequired();
        entity.Property(x => x.AddedAt).IsRequired();

        entity.HasIndex(x => new { x.CalendarEntryId, x.EmployeeId })
            .IsUnique()
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ux_calendar_entry_participants_active_pair");

        entity.HasOne<CalendarEntry>()
            .WithMany()
            .HasForeignKey(x => x.CalendarEntryId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_calendar_entry_participants_entry");
    }

    private static void ConfigureCalendarExternalParticipants(EntityTypeBuilder<CalendarExternalParticipant> entity)
    {
        entity.ToTable("calendar_external_participants", table =>
        {
            table.HasCheckConstraint(
                "ck_calendar_external_participants_display_name_canonical",
                """
                display_name IS NOT NULL
                AND display_name = btrim(display_name, E' \t\n\r')
                AND char_length(display_name) BETWEEN 1 AND 200
                """);

            table.HasCheckConstraint(
                "ck_calendar_external_participants_organization_canonical",
                """
                organization_name IS NULL
                OR
                (
                  organization_name = btrim(organization_name, E' \t\n\r')
                  AND char_length(organization_name) BETWEEN 1 AND 200
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_external_participants_email_canonical",
                """
                email IS NULL
                OR
                (
                  email = btrim(email, E' \t\n\r')
                  AND char_length(email) BETWEEN 1 AND 320
                  AND email = lower(email)
                )
                """);

            table.HasCheckConstraint(
                "ck_calendar_external_participants_removal_chronology",
                """
                removed_at IS NULL
                OR
                (
                  removed_at IS NOT NULL
                  AND created_at IS NOT NULL
                  AND removed_at >= created_at
                )
                """);
        });

        entity.HasKey(x => x.Id).HasName("pk_calendar_external_participants");
        entity.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        entity.Property(x => x.OrganizationName).HasMaxLength(200);
        entity.Property(x => x.Email).HasMaxLength(320);
        entity.Property(x => x.CreatedAt).IsRequired();

        entity.HasIndex(x => x.CalendarEntryId)
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ix_calendar_external_participants_active");

        entity.HasOne<CalendarEntry>()
            .WithMany()
            .HasForeignKey(x => x.CalendarEntryId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_calendar_external_participants_entry");
    }
}
