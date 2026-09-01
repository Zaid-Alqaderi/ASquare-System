using A.Square.InternalSystem.Foundation.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class FoundationEntityModelContributor : IEntityModelContributor
{
    public void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Employee>(entity =>
        {
            entity.ToTable("employees", table => table.HasCheckConstraint(
                "ck_employees_status",
                "employment_status IN ('PendingOnboarding', 'Active', 'Deactivated')"));
            entity.HasKey(employee => employee.Id);
            entity.Property(employee => employee.Id).HasColumnName("id");
            entity.Property(employee => employee.EmployeeNumber).HasColumnName("employee_number").HasMaxLength(64).IsRequired();
            entity.Property(employee => employee.DisplayName).HasColumnName("display_name").HasMaxLength(255).IsRequired();
            entity.Property(employee => employee.WorkEmail).HasColumnName("work_email").HasMaxLength(320).IsRequired();
            entity.Property(employee => employee.EmploymentStatus).HasColumnName("employment_status").HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(employee => employee.HiredAt).HasColumnName("hired_at").IsRequired();
            entity.Property(employee => employee.ActivatedAt).HasColumnName("activated_at");
            entity.Property(employee => employee.DeactivatedAt).HasColumnName("deactivated_at");
            entity.Property(employee => employee.CreatedByEmployeeId).HasColumnName("created_by_employee_id");
            entity.Property(employee => employee.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(employee => employee.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.Property(employee => employee.RowVersion).HasColumnName("row_version").IsConcurrencyToken().HasDefaultValue(1L);
            entity.HasIndex(employee => employee.EmployeeNumber).IsUnique();
            entity.HasIndex(employee => employee.WorkEmail).IsUnique();
            entity.HasOne<Employee>().WithMany().HasForeignKey(employee => employee.CreatedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("roles");
            entity.HasKey(role => role.Id);
            entity.Property(role => role.Id).HasColumnName("id");
            entity.Property(role => role.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
            entity.Property(role => role.DisplayName).HasColumnName("display_name").HasMaxLength(255).IsRequired();
            entity.HasIndex(role => role.Code).IsUnique();
        });

        modelBuilder.Entity<Department>(entity =>
        {
            entity.ToTable("departments", table => table.HasCheckConstraint(
                "ck_departments_values",
                "length(code) > 0 AND length(display_name) > 0"));
            entity.HasKey(department => department.Id);
            entity.Property(department => department.Id).HasColumnName("id");
            entity.Property(department => department.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
            entity.Property(department => department.DisplayName).HasColumnName("display_name").HasMaxLength(255).IsRequired();
            entity.Property(department => department.IsActive).HasColumnName("is_active").IsRequired();
            entity.Property(department => department.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(department => department.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.HasIndex(department => department.Code).IsUnique();
        });

        modelBuilder.Entity<EmployeeDepartmentMembership>(entity =>
        {
            entity.ToTable("employee_department_memberships", table => table.HasCheckConstraint(
                "ck_employee_department_memberships_period",
                "ended_at IS NULL OR ended_at > started_at"));
            entity.HasKey(membership => membership.Id);
            entity.Property(membership => membership.Id).HasColumnName("id");
            entity.Property(membership => membership.EmployeeId).HasColumnName("employee_id");
            entity.Property(membership => membership.DepartmentId).HasColumnName("department_id");
            entity.Property(membership => membership.StartedAt).HasColumnName("started_at").IsRequired();
            entity.Property(membership => membership.EndedAt).HasColumnName("ended_at");
            entity.Property(membership => membership.AssignedByEmployeeId).HasColumnName("assigned_by_employee_id");
            entity.Property(membership => membership.ChangeReason).HasColumnName("change_reason").HasMaxLength(1000);
            entity.Property(membership => membership.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.HasOne<Employee>().WithMany().HasForeignKey(membership => membership.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Department>().WithMany().HasForeignKey(membership => membership.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(membership => membership.AssignedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(membership => membership.EmployeeId).IsUnique().HasFilter("ended_at IS NULL");
            entity.HasIndex(membership => new { membership.DepartmentId, membership.EndedAt });
        });

        modelBuilder.Entity<EmployeeRoleAssignment>(entity =>
        {
            entity.ToTable("employee_role_assignments");
            entity.HasKey(assignment => assignment.Id);
            entity.Property(assignment => assignment.Id).HasColumnName("id");
            entity.Property(assignment => assignment.EmployeeId).HasColumnName("employee_id");
            entity.Property(assignment => assignment.RoleId).HasColumnName("role_id");
            entity.Property(assignment => assignment.ScopeDepartmentId).HasColumnName("scope_department_id");
            entity.Property(assignment => assignment.StartedAt).HasColumnName("started_at").IsRequired();
            entity.Property(assignment => assignment.EndedAt).HasColumnName("ended_at");
            entity.Property(assignment => assignment.AssignedByEmployeeId).HasColumnName("assigned_by_employee_id");
            entity.Property(assignment => assignment.Reason).HasColumnName("reason").HasMaxLength(1000);
            entity.Property(assignment => assignment.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.HasOne(assignment => assignment.Employee).WithMany().HasForeignKey(assignment => assignment.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(assignment => assignment.Role).WithMany().HasForeignKey(assignment => assignment.RoleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Department>().WithMany().HasForeignKey(assignment => assignment.ScopeDepartmentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(assignment => assignment.AssignedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(assignment => new { assignment.EmployeeId, assignment.RoleId }).IsUnique().HasFilter("ended_at IS NULL");
            entity.HasIndex(assignment => new { assignment.RoleId, assignment.ScopeDepartmentId })
                .IsUnique()
                .HasFilter("ended_at IS NULL AND scope_department_id IS NOT NULL");
        });

        modelBuilder.Entity<EmployeeIdentityLink>(entity =>
        {
            entity.ToTable("employee_identity_links", table => table.HasCheckConstraint(
                "ck_employee_identity_links_values",
                "length(identity_provider) > 0 AND length(subject_id) > 0"));
            entity.HasKey(link => link.Id);
            entity.Property(link => link.Id).HasColumnName("id");
            entity.Property(link => link.EmployeeId).HasColumnName("employee_id");
            entity.Property(link => link.IdentityProvider).HasColumnName("identity_provider").HasMaxLength(128).IsRequired();
            entity.Property(link => link.TenantId).HasColumnName("tenant_id").HasMaxLength(128);
            entity.Property(link => link.SubjectId).HasColumnName("subject_id").HasMaxLength(255).IsRequired();
            entity.Property(link => link.LinkedAt).HasColumnName("linked_at").IsRequired();
            entity.Property(link => link.UnlinkedAt).HasColumnName("unlinked_at");
            entity.Property(link => link.LinkedByEmployeeId).HasColumnName("linked_by_employee_id");
            entity.HasOne(link => link.Employee).WithMany().HasForeignKey(link => link.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(link => link.LinkedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(link => new { link.IdentityProvider, link.SubjectId })
                .IsUnique()
                .HasFilter("tenant_id IS NULL AND unlinked_at IS NULL");
            entity.HasIndex(link => new { link.IdentityProvider, link.TenantId, link.SubjectId })
                .IsUnique()
                .HasFilter("tenant_id IS NOT NULL AND unlinked_at IS NULL");
            entity.HasIndex(link => new { link.EmployeeId, link.UnlinkedAt });
        });

        modelBuilder.Entity<AuditEvent>(entity =>
        {
            entity.ToTable("audit_events");
            entity.HasKey(audit => audit.Id);
            entity.Property(audit => audit.Id).HasColumnName("id");
            entity.Property(audit => audit.ActorEmployeeId).HasColumnName("actor_employee_id");
            entity.Property(audit => audit.Operation).HasColumnName("operation").HasMaxLength(64).IsRequired();
            entity.Property(audit => audit.TargetType).HasColumnName("target_type").HasMaxLength(128).IsRequired();
            entity.Property(audit => audit.TargetId).HasColumnName("target_id");
            entity.Property(audit => audit.BeforeSnapshot).HasColumnName("before_snapshot").HasColumnType("jsonb");
            entity.Property(audit => audit.AfterSnapshot).HasColumnName("after_snapshot").HasColumnType("jsonb");
            entity.Property(audit => audit.CorrelationId).HasColumnName("correlation_id");
            entity.Property(audit => audit.OccurredAt).HasColumnName("occurred_at").IsRequired();
            entity.HasOne<Employee>().WithMany().HasForeignKey(audit => audit.ActorEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(audit => new { audit.TargetType, audit.TargetId, audit.OccurredAt });
        });
    }
}
