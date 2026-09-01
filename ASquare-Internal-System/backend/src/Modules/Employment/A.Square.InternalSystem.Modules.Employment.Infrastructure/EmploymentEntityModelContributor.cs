using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Employment.Infrastructure;

public sealed class EmploymentEntityModelContributor : IEntityModelContributor
{
    public void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EmployeeJobAssignment>(entity =>
        {
            entity.ToTable("employee_job_assignments", table => table.HasCheckConstraint(
                "ck_employee_job_assignments_period",
                "ended_at IS NULL OR ended_at > started_at"));
            entity.HasKey(assignment => assignment.Id);
            entity.Property(assignment => assignment.Id).HasColumnName("id");
            entity.Property(assignment => assignment.EmployeeId).HasColumnName("employee_id");
            entity.Property(assignment => assignment.JobTitle).HasColumnName("job_title").HasMaxLength(255).IsRequired();
            entity.Property(assignment => assignment.StartedAt).HasColumnName("started_at").IsRequired();
            entity.Property(assignment => assignment.EndedAt).HasColumnName("ended_at");
            entity.Property(assignment => assignment.ChangeReason).HasColumnName("change_reason").HasMaxLength(1000).IsRequired();
            entity.Property(assignment => assignment.AssignedByEmployeeId).HasColumnName("assigned_by_employee_id");
            entity.Property(assignment => assignment.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.HasOne(assignment => assignment.Employee).WithMany().HasForeignKey(assignment => assignment.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(assignment => assignment.AssignedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(assignment => assignment.EmployeeId).IsUnique().HasFilter("ended_at IS NULL");
            entity.HasIndex(assignment => new { assignment.EmployeeId, assignment.StartedAt });
        });

        modelBuilder.Entity<EmployeeStatusHistory>(entity =>
        {
            entity.ToTable("employee_status_history", table => table.HasCheckConstraint(
                "ck_employee_status_history_values",
                "(previous_status IS NULL OR previous_status <> new_status) AND new_status IN ('PendingOnboarding', 'Active', 'Deactivated') AND (new_status <> 'Deactivated' OR length(coalesce(reason, '')) > 0)"));
            entity.HasKey(history => history.Id);
            entity.Property(history => history.Id).HasColumnName("id");
            entity.Property(history => history.EmployeeId).HasColumnName("employee_id");
            entity.Property(history => history.PreviousStatus).HasColumnName("previous_status").HasConversion<string>().HasMaxLength(32);
            entity.Property(history => history.NewStatus).HasColumnName("new_status").HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(history => history.Reason).HasColumnName("reason").HasMaxLength(1000);
            entity.Property(history => history.ChangedByEmployeeId).HasColumnName("changed_by_employee_id");
            entity.Property(history => history.ChangedAt).HasColumnName("changed_at").IsRequired();
            entity.Property(history => history.OperationId).HasColumnName("operation_id");
            entity.HasOne(history => history.Employee).WithMany().HasForeignKey(history => history.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(history => history.ChangedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(history => new { history.EmployeeId, history.OperationId }).IsUnique();
            entity.HasIndex(history => new { history.EmployeeId, history.ChangedAt });
        });

        modelBuilder.Entity<EmploymentChangeSet>(entity =>
        {
            entity.ToTable("employment_change_sets");
            entity.HasKey(changeSet => changeSet.Id);
            entity.Property(changeSet => changeSet.Id).HasColumnName("id");
            entity.Property(changeSet => changeSet.TargetEmployeeId).HasColumnName("target_employee_id");
            entity.Property(changeSet => changeSet.OperationType).HasColumnName("operation_type").HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(changeSet => changeSet.PerformedByEmployeeId).HasColumnName("performed_by_employee_id");
            entity.Property(changeSet => changeSet.Reason).HasColumnName("reason").HasMaxLength(1000).IsRequired();
            entity.Property(changeSet => changeSet.BeforeSnapshot).HasColumnName("before_snapshot").HasColumnType("jsonb");
            entity.Property(changeSet => changeSet.AfterSnapshot).HasColumnName("after_snapshot").HasColumnType("jsonb");
            entity.Property(changeSet => changeSet.CorrelationId).HasColumnName("correlation_id");
            entity.Property(changeSet => changeSet.PerformedAt).HasColumnName("performed_at").IsRequired();
            entity.HasOne(changeSet => changeSet.TargetEmployee).WithMany().HasForeignKey(changeSet => changeSet.TargetEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(changeSet => changeSet.PerformedByEmployee).WithMany().HasForeignKey(changeSet => changeSet.PerformedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(changeSet => new { changeSet.TargetEmployeeId, changeSet.PerformedAt });
            entity.HasIndex(changeSet => changeSet.CorrelationId);
        });

        modelBuilder.Entity<OrganizationalGroup>(entity =>
        {
            entity.ToTable("organizational_groups", table => table.HasCheckConstraint(
                "ck_organizational_groups_values",
                "length(code) > 0 AND length(display_name) > 0"));
            entity.HasKey(group => group.Id);
            entity.Property(group => group.Id).HasColumnName("id");
            entity.Property(group => group.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
            entity.Property(group => group.DisplayName).HasColumnName("display_name").HasMaxLength(255).IsRequired();
            entity.Property(group => group.IsActive).HasColumnName("is_active").IsRequired();
            entity.Property(group => group.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.HasIndex(group => group.Code).IsUnique();
        });

        modelBuilder.Entity<OrganizationalGroupMembership>(entity =>
        {
            entity.ToTable("organizational_group_memberships", table => table.HasCheckConstraint(
                "ck_organizational_group_memberships_period",
                "ended_at IS NULL OR ended_at > started_at"));
            entity.HasKey(membership => membership.Id);
            entity.Property(membership => membership.Id).HasColumnName("id");
            entity.Property(membership => membership.OrganizationalGroupId).HasColumnName("organizational_group_id");
            entity.Property(membership => membership.EmployeeId).HasColumnName("employee_id");
            entity.Property(membership => membership.StartedAt).HasColumnName("started_at").IsRequired();
            entity.Property(membership => membership.EndedAt).HasColumnName("ended_at");
            entity.Property(membership => membership.AssignedByEmployeeId).HasColumnName("assigned_by_employee_id");
            entity.Property(membership => membership.Reason).HasColumnName("reason").HasMaxLength(1000);
            entity.Property(membership => membership.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.HasOne(membership => membership.OrganizationalGroup).WithMany().HasForeignKey(membership => membership.OrganizationalGroupId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(membership => membership.Employee).WithMany().HasForeignKey(membership => membership.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(membership => membership.AssignedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(membership => new { membership.OrganizationalGroupId, membership.EmployeeId }).IsUnique().HasFilter("ended_at IS NULL");
            entity.HasIndex(membership => new { membership.EmployeeId, membership.EndedAt });
        });
    }
}
