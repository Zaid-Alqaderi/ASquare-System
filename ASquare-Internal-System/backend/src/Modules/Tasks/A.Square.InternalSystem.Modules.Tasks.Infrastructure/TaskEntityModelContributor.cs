using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Tasks.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Tasks.Infrastructure;

public sealed class TaskEntityModelContributor : IEntityModelContributor
{
    public void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TaskItem>(entity =>
        {
            entity.ToTable("tasks", table => table.HasCheckConstraint(
                "ck_tasks_values",
                "length(title) > 0 AND length(description) > 0 AND length(time_zone_id) > 0 AND priority IN ('Low', 'Normal', 'High', 'Urgent')"));
            entity.HasKey(task => task.Id);
            entity.Property(task => task.Id).HasColumnName("id");
            entity.Property(task => task.Title).HasColumnName("title").HasMaxLength(255).IsRequired();
            entity.Property(task => task.Description).HasColumnName("description").HasMaxLength(4000).IsRequired();
            entity.Property(task => task.Priority).HasColumnName("priority").HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(task => task.DeadlineAt).HasColumnName("deadline_at").IsRequired();
            entity.Property(task => task.TimeZoneId).HasColumnName("time_zone_id").HasMaxLength(128).IsRequired();
            entity.Property(task => task.CreatedByEmployeeId).HasColumnName("created_by_employee_id");
            entity.Property(task => task.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(task => task.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.Property(task => task.CancelledAt).HasColumnName("cancelled_at");
            entity.Property(task => task.CancelledByEmployeeId).HasColumnName("cancelled_by_employee_id");
            entity.Property(task => task.ArchivedAt).HasColumnName("archived_at");
            entity.Property(task => task.RowVersion).HasColumnName("row_version").IsConcurrencyToken().HasDefaultValue(1L);
            entity.HasOne<Employee>().WithMany().HasForeignKey(task => task.CreatedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(task => task.CancelledByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(task => new { task.ArchivedAt, task.UpdatedAt });
            entity.HasIndex(task => new { task.CreatedByEmployeeId, task.ArchivedAt });
            entity.HasIndex(task => task.DeadlineAt);
        });

        modelBuilder.Entity<TaskAssignment>(entity =>
        {
            entity.ToTable("task_assignments", table => table.HasCheckConstraint(
                "ck_task_assignments_values",
                "status IN ('PendingAcceptance', 'Accepted', 'InProgress', 'Completed', 'Rejected', 'Withdrawn', 'Replaced') AND (status <> 'Rejected' OR length(coalesce(rejection_reason, '')) > 0) AND (status <> 'Withdrawn' OR (withdrawn_at IS NOT NULL AND withdrawn_by_employee_id IS NOT NULL)) AND (status <> 'Replaced' OR replacement_assignment_id IS NOT NULL)"));
            entity.HasKey(assignment => assignment.Id);
            entity.Property(assignment => assignment.Id).HasColumnName("id");
            entity.Property(assignment => assignment.TaskId).HasColumnName("task_id");
            entity.Property(assignment => assignment.AssigneeEmployeeId).HasColumnName("assignee_employee_id");
            entity.Property(assignment => assignment.AssigneeDepartmentIdSnapshot).HasColumnName("assignee_department_id_snapshot");
            entity.Property(assignment => assignment.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(assignment => assignment.AssignedByEmployeeId).HasColumnName("assigned_by_employee_id");
            entity.Property(assignment => assignment.AssignedAt).HasColumnName("assigned_at").IsRequired();
            entity.Property(assignment => assignment.AcceptedAt).HasColumnName("accepted_at");
            entity.Property(assignment => assignment.StartedAt).HasColumnName("started_at");
            entity.Property(assignment => assignment.CompletedAt).HasColumnName("completed_at");
            entity.Property(assignment => assignment.RejectedAt).HasColumnName("rejected_at");
            entity.Property(assignment => assignment.RejectionReason).HasColumnName("rejection_reason").HasMaxLength(4000);
            entity.Property(assignment => assignment.WithdrawnAt).HasColumnName("withdrawn_at");
            entity.Property(assignment => assignment.WithdrawnByEmployeeId).HasColumnName("withdrawn_by_employee_id");
            entity.Property(assignment => assignment.ReplacementAssignmentId).HasColumnName("replacement_assignment_id");
            entity.Property(assignment => assignment.RowVersion).HasColumnName("row_version").IsConcurrencyToken().HasDefaultValue(1L);
            entity.HasOne(assignment => assignment.Task).WithMany(task => task.Assignments).HasForeignKey(assignment => assignment.TaskId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(assignment => assignment.AssigneeEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(assignment => assignment.AssignedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(assignment => assignment.WithdrawnByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<TaskAssignment>().WithMany().HasForeignKey(assignment => assignment.ReplacementAssignmentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(assignment => new { assignment.TaskId, assignment.AssigneeEmployeeId })
                .IsUnique()
                .HasFilter("status IN ('PendingAcceptance', 'Accepted', 'InProgress', 'Rejected')");
            entity.HasIndex(assignment => new { assignment.AssigneeEmployeeId, assignment.Status });
            entity.HasIndex(assignment => new { assignment.AssigneeDepartmentIdSnapshot, assignment.Status });
            entity.HasIndex(assignment => new { assignment.TaskId, assignment.Status });
        });

        modelBuilder.Entity<TaskAssignmentStatusHistory>(entity =>
        {
            entity.ToTable("task_assignment_status_history", table => table.HasCheckConstraint(
                "ck_task_assignment_status_history_values",
                "previous_status <> new_status AND version_after = version_before + 1 AND (new_status <> 'Rejected' OR length(coalesce(reason, '')) > 0)"));
            entity.HasKey(history => history.Id);
            entity.Property(history => history.Id).HasColumnName("id");
            entity.Property(history => history.TaskAssignmentId).HasColumnName("task_assignment_id");
            entity.Property(history => history.PreviousStatus).HasColumnName("previous_status").HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(history => history.NewStatus).HasColumnName("new_status").HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(history => history.ChangedByEmployeeId).HasColumnName("changed_by_employee_id");
            entity.Property(history => history.Reason).HasColumnName("reason").HasMaxLength(4000);
            entity.Property(history => history.OperationId).HasColumnName("operation_id");
            entity.Property(history => history.VersionBefore).HasColumnName("version_before");
            entity.Property(history => history.VersionAfter).HasColumnName("version_after");
            entity.Property(history => history.ChangedAt).HasColumnName("changed_at").IsRequired();
            entity.HasOne(history => history.TaskAssignment).WithMany().HasForeignKey(history => history.TaskAssignmentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(history => history.ChangedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(history => new { history.TaskAssignmentId, history.OperationId }).IsUnique();
            entity.HasIndex(history => new { history.TaskAssignmentId, history.ChangedAt });
        });
    }
}
