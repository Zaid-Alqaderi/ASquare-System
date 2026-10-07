using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.MeetingDetails.Domain;
using A.Square.InternalSystem.Notes.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Profiles.Domain;
using A.Square.InternalSystem.Projects.Domain;
using A.Square.InternalSystem.Reports.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.TaskManagement.Domain;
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

        modelBuilder.Entity<MeetingNote>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(note => note.AuthorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_notes_author_employee");

        modelBuilder.Entity<MeetingDiscussionPoint>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(point => point.AuthorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_discussion_points_author_employee");

        modelBuilder.Entity<MeetingDecision>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(decision => decision.AuthorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_decisions_author_employee");

        modelBuilder.Entity<MeetingActionItem>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(item => item.OwnerEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_action_items_owner_employee");

        modelBuilder.Entity<MeetingActionItem>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(item => item.AuthorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_action_items_author_employee");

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

        modelBuilder.Entity<TaskItem>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(task => task.CreatedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_tasks_created_by");

        modelBuilder.Entity<TaskItem>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(task => task.CancelledByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_tasks_cancelled_by");

        modelBuilder.Entity<TaskItem>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(task => task.ArchivedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_tasks_archived_by");

        modelBuilder.Entity<TaskItem>()
            .HasOne<Project>()
            .WithMany()
            .HasForeignKey(task => task.ProjectId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_tasks_project");

        // No CHECK can compare tasks.column_id's board with tasks.project_id (CHECKs cannot reference other tables).
        // That rule is enforced in the application layer: Phase 2's MoveTaskAsync rejects a move when
        // column.Board.ProjectId != task.ProjectId. See the note in ProjectsModelConfigurationContributor.
        modelBuilder.Entity<TaskItem>()
            .HasOne<ProjectBoardColumn>()
            .WithMany()
            .HasForeignKey(task => task.ColumnId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_tasks_column");

        modelBuilder.Entity<TaskAssignment>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(assignment => assignment.AssigneeEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_task_assignments_assignee");

        modelBuilder.Entity<TaskAssignment>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(assignment => assignment.AssignedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_task_assignments_assigned_by");

        modelBuilder.Entity<TaskAssignment>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(assignment => assignment.WithdrawnByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_task_assignments_withdrawn_by");

        modelBuilder.Entity<TaskAssignment>()
            .HasOne<Department>()
            .WithMany()
            .HasForeignKey(assignment => assignment.AssigneeDepartmentIdSnapshot)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_task_assignments_department_snapshot");

        modelBuilder.Entity<TaskAssignmentStatusHistory>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(history => history.ChangedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_task_assignment_status_history_changed_by");

        modelBuilder.Entity<RepositoryFile>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(file => file.OwnerEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_files_owner");

        modelBuilder.Entity<RepositoryFile>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(file => file.ArchivedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_files_archived_by");

        modelBuilder.Entity<RepositoryFile>()
            .HasOne<Project>()
            .WithMany()
            .HasForeignKey(file => file.ProjectId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_files_project");

        modelBuilder.Entity<RepositoryExternalLink>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(link => link.OwnerEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_external_links_owner");

        modelBuilder.Entity<RepositoryExternalLink>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(link => link.ArchivedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_external_links_archived_by");

        modelBuilder.Entity<RepositoryFileVersion>()
            .HasOne<StoredFileObject>()
            .WithMany()
            .HasForeignKey(version => version.StoredFileObjectId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_file_versions_stored_object");

        modelBuilder.Entity<RepositoryFileVersion>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(version => version.UploadedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_file_versions_uploaded_by");

        modelBuilder.Entity<RepositoryFileAccessAuditEvent>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(audit => audit.ActorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_file_access_audit_actor");

        modelBuilder.Entity<Project>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(project => project.OwnerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_projects_owner");

        modelBuilder.Entity<Project>()
            .HasOne<Department>()
            .WithMany()
            .HasForeignKey(project => project.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_projects_department");

        modelBuilder.Entity<Project>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(project => project.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_projects_created_by");

        modelBuilder.Entity<ProjectMember>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(member => member.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_project_members_employee");

        modelBuilder.Entity<ProjectDoc>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(doc => doc.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_project_docs_created_by");

        modelBuilder.Entity<Report>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(report => report.AuthorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_reports_author_employee");

        modelBuilder.Entity<ReportRecipient>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(recipient => recipient.ReviewerEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_report_recipients_reviewer_employee");

        modelBuilder.Entity<ReportAttachment>()
            .HasOne<StoredFileObject>()
            .WithMany()
            .HasForeignKey(attachment => attachment.StoredFileObjectId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_report_attachments_stored_file_object");

        modelBuilder.Entity<ReportAttachment>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(attachment => attachment.UploadedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_report_attachments_uploaded_by_employee");

        modelBuilder.Entity<PersonalNote>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(note => note.OwnerEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_personal_notes_owner_employee");
    }
}
