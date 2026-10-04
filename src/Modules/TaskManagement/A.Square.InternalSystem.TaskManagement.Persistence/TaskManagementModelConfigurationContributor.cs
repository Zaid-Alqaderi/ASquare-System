using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.TaskManagement.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.TaskManagement.Persistence;

public sealed class TaskManagementModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureTasks(modelBuilder.Entity<TaskItem>());
        ConfigureAssignments(modelBuilder.Entity<TaskAssignment>());
        ConfigureHistory(modelBuilder.Entity<TaskAssignmentStatusHistory>());
    }

    private static void ConfigureTasks(EntityTypeBuilder<TaskItem> entity)
    {
        entity.ToTable("tasks", table =>
        {
            table.HasCheckConstraint(
                "ck_tasks_title_nonempty",
                "length(btrim(title)) > 0");
            table.HasCheckConstraint(
                "ck_tasks_description_nonempty_when_present",
                "description IS NULL OR length(btrim(description)) > 0");
            table.HasCheckConstraint(
                "ck_tasks_priority",
                "priority IN ('Low', 'Normal', 'High', 'Urgent')");
            table.HasCheckConstraint(
                "ck_tasks_time_zone_id_nonempty",
                "length(btrim(time_zone_id)) > 0");
            table.HasCheckConstraint(
                "ck_tasks_cancel_pair",
                """
                (cancelled_at IS NULL AND cancelled_by_employee_id IS NULL)
                OR
                (cancelled_at IS NOT NULL AND cancelled_by_employee_id IS NOT NULL)
                """);
            table.HasCheckConstraint(
                "ck_tasks_archive_pair",
                """
                (archived_at IS NULL AND archived_by_employee_id IS NULL)
                OR
                (archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)
                """);
            table.HasCheckConstraint(
                "ck_tasks_timestamp_chronology",
                """
                updated_at >= created_at
                AND (cancelled_at IS NULL OR cancelled_at >= created_at)
                AND (archived_at IS NULL OR archived_at >= created_at)
                AND (archived_at IS NULL OR updated_at >= archived_at)
                """);
        });

        entity.HasKey(task => task.Id).HasName("pk_tasks");
        entity.Property(task => task.Title).HasMaxLength(255).IsRequired();
        entity.Property(task => task.Description).HasMaxLength(4000);
        entity.Property(task => task.Priority).HasMaxLength(16).IsRequired();
        entity.Property(task => task.DeadlineAt).IsRequired();
        entity.Property(task => task.TimeZoneId).HasMaxLength(128).IsRequired();
        entity.Property(task => task.RowVersion).IsConcurrencyToken().IsRequired();
        entity.Property(task => task.Position).HasDefaultValue(0d);
        entity.Ignore(task => task.IsArchived);
        entity.Ignore(task => task.IsCancelled);

        entity.HasIndex(task => task.DeadlineAt).HasDatabaseName("ix_tasks_deadline_at");
        entity.HasIndex(task => new { task.ArchivedAt, task.UpdatedAt })
            .HasDatabaseName("ix_tasks_archived_at_updated_at");
        entity.HasIndex(task => new { task.CreatedByEmployeeId, task.ArchivedAt })
            .HasDatabaseName("ix_tasks_created_by_archived_at");

        entity.HasMany(task => task.Assignments)
            .WithOne(assignment => assignment.Task)
            .HasForeignKey(assignment => assignment.TaskId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_task_assignments_task");
    }

    private static void ConfigureAssignments(EntityTypeBuilder<TaskAssignment> entity)
    {
        entity.ToTable("task_assignments", table =>
        {
            table.HasCheckConstraint(
                "ck_task_assignments_status",
                "status IN ('PendingAcceptance', 'Accepted', 'InProgress', 'Completed', 'Rejected', 'Withdrawn', 'Replaced')");
            table.HasCheckConstraint(
                "ck_task_assignments_rejection",
                "status <> 'Rejected' OR (rejected_at IS NOT NULL AND length(btrim(coalesce(rejection_reason, ''))) > 0)");
            table.HasCheckConstraint(
                "ck_task_assignments_withdrawal",
                "status <> 'Withdrawn' OR (withdrawn_at IS NOT NULL AND withdrawn_by_employee_id IS NOT NULL)");
            table.HasCheckConstraint(
                "ck_task_assignments_replacement",
                "status <> 'Replaced' OR (replacement_assignment_id IS NOT NULL AND replacement_assignment_id <> id)");
            table.HasCheckConstraint(
                "ck_task_assignments_completed",
                "status <> 'Completed' OR completed_at IS NOT NULL");
        });

        entity.HasKey(assignment => assignment.Id).HasName("pk_task_assignments");
        entity.Property(assignment => assignment.Status).HasMaxLength(24).IsRequired();
        entity.Property(assignment => assignment.RejectionReason).HasMaxLength(4000);
        entity.Property(assignment => assignment.RowVersion).IsConcurrencyToken().IsRequired();

        entity.HasOne<TaskAssignment>()
            .WithMany()
            .HasForeignKey(assignment => assignment.ReplacementAssignmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_task_assignments_replacement");

        entity.HasIndex(assignment => new { assignment.TaskId, assignment.AssigneeEmployeeId })
            .IsUnique()
            .HasFilter("status IN ('PendingAcceptance', 'Accepted', 'InProgress', 'Rejected')")
            .HasDatabaseName("ux_task_assignments_unresolved_assignee");
        entity.HasIndex(assignment => new { assignment.AssigneeEmployeeId, assignment.Status })
            .HasDatabaseName("ix_task_assignments_assignee_status");
        entity.HasIndex(assignment => new { assignment.AssigneeDepartmentIdSnapshot, assignment.Status })
            .HasDatabaseName("ix_task_assignments_department_status");
        entity.HasIndex(assignment => new { assignment.TaskId, assignment.Status })
            .HasDatabaseName("ix_task_assignments_task_status");
    }

    private static void ConfigureHistory(EntityTypeBuilder<TaskAssignmentStatusHistory> entity)
    {
        entity.ToTable("task_assignment_status_history", table =>
        {
            table.HasCheckConstraint(
                "ck_task_assignment_status_history_transition",
                "previous_status <> new_status AND version_before <> version_after");
            table.HasCheckConstraint(
                "ck_task_assignment_status_history_rejection_reason",
                "new_status <> 'Rejected' OR length(btrim(coalesce(reason, ''))) > 0");
        });

        entity.HasKey(history => history.Id).HasName("pk_task_assignment_status_history");
        entity.Property(history => history.PreviousStatus).HasMaxLength(24).IsRequired();
        entity.Property(history => history.NewStatus).HasMaxLength(24).IsRequired();
        entity.Property(history => history.Reason).HasMaxLength(4000);
        entity.Property(history => history.OperationId).IsRequired();
        entity.Property(history => history.VersionBefore).IsRequired();
        entity.Property(history => history.VersionAfter).IsRequired();

        entity.HasOne(history => history.TaskAssignment)
            .WithMany()
            .HasForeignKey(history => history.TaskAssignmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_task_assignment_status_history_assignment");

        entity.HasIndex(history => new { history.TaskAssignmentId, history.OperationId })
            .IsUnique()
            .HasDatabaseName("ux_task_assignment_status_history_operation");
        entity.HasIndex(history => new { history.TaskAssignmentId, history.ChangedAt })
            .HasDatabaseName("ix_task_assignment_status_history_changed_at");
    }
}
