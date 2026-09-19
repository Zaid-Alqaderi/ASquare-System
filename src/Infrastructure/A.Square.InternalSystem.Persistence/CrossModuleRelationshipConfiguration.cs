using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.MeetingDetails.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Profiles.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Central Persistence configures cross-module foreign keys after module contributors register entities.
/// </summary>
internal static class CrossModuleRelationshipConfiguration
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SharedAuditEvent>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(auditEvent => auditEvent.ActorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_shared_audit_events_actor_employee");

        modelBuilder.Entity<EmployeeProfile>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(profile => profile.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_employee_profiles_employee");

        modelBuilder.Entity<CalendarEntry>()
            .HasOne<Department>()
            .WithMany()
            .HasForeignKey(entry => entry.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_calendar_entries_department");

        modelBuilder.Entity<CalendarEntry>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(entry => entry.CreatedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_calendar_entries_created_by");

        modelBuilder.Entity<CalendarEntry>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(entry => entry.CancelledByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_calendar_entries_cancelled_by");

        modelBuilder.Entity<CalendarEntry>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(entry => entry.ArchivedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_calendar_entries_archived_by");

        modelBuilder.Entity<CalendarEntryParticipant>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(participant => participant.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_calendar_entry_participants_employee");

        modelBuilder.Entity<CalendarEntryParticipant>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(participant => participant.AddedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_calendar_entry_participants_added_by");

        modelBuilder.Entity<MeetingDetailsAggregate>()
            .HasOne<CalendarEntry>()
            .WithMany()
            .HasForeignKey(details => details.CalendarEntryId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_details_calendar_entry");

        modelBuilder.Entity<MeetingDetailsAggregate>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(details => details.RecordedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_details_recorded_by_employee");

        modelBuilder.Entity<MeetingActionItem>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(item => item.OwnerEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_action_items_owner_employee");

        modelBuilder.Entity<Vendor>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(vendor => vendor.CreatedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_vendors_created_by");

        modelBuilder.Entity<Vendor>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(vendor => vendor.ArchivedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_vendors_archived_by");
    }
}
