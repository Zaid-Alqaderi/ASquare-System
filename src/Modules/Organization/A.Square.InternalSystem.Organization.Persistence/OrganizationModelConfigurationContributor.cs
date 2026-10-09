using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Organization.Persistence;

public sealed class OrganizationModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureDepartments(modelBuilder.Entity<Department>());
        ConfigureEmployees(modelBuilder.Entity<Employee>());
        ConfigureIdentityLinks(modelBuilder.Entity<EmployeeIdentityLink>());
        ConfigureJobAssignments(modelBuilder.Entity<EmployeeJobAssignment>());
        ConfigureDepartmentMemberships(modelBuilder.Entity<EmployeeDepartmentMembership>());
        ConfigureRoles(modelBuilder.Entity<Role>());
        ConfigureRoleAssignments(modelBuilder.Entity<EmployeeRoleAssignment>());
        ConfigureOrganizationalGroups(modelBuilder.Entity<OrganizationalGroup>());
        ConfigureOrganizationalGroupMemberships(modelBuilder.Entity<OrganizationalGroupMembership>());
        ConfigurePermissions(modelBuilder.Entity<Permission>());
        ConfigureGroupPermissionGrants(modelBuilder.Entity<OrganizationalGroupPermissionGrant>());
        ConfigureMembershipPermissionGrants(modelBuilder.Entity<OrganizationalGroupMembershipPermissionGrant>());
        ConfigureStatusHistory(modelBuilder.Entity<EmployeeStatusHistory>());
        ConfigureEmploymentChangeSets(modelBuilder.Entity<EmploymentChangeSet>());
        ConfigureStrikes(modelBuilder.Entity<EmployeeStrike>());
    }

    private static void ConfigureDepartments(EntityTypeBuilder<Department> entity)
    {
        entity.ToTable("departments", table => table.HasCheckConstraint(
            "ck_departments_code_normalized",
            "btrim(code) <> '' AND normalized_code = upper(btrim(code))"));
        entity.HasKey(x => x.Id).HasName("pk_departments");
        entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
        entity.Property(x => x.NormalizedCode).HasMaxLength(64).IsRequired();
        entity.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        entity.Property(x => x.RowVersion).IsConcurrencyToken();
        entity.HasIndex(x => x.NormalizedCode).IsUnique().HasDatabaseName("ux_departments_code");
        entity.HasData(
            SeedDepartment(FoundationReferenceData.Departments.ItSolutionsId, "IT_SOLUTIONS", "IT Solutions"),
            SeedDepartment(FoundationReferenceData.Departments.MarketingId, "MARKETING", "Marketing"),
            SeedDepartment(FoundationReferenceData.Departments.EventsId, "EVENTS", "Events"));
    }

    private static void ConfigureEmployees(EntityTypeBuilder<Employee> entity)
    {
        entity.ToTable("employees", table =>
        {
            table.HasCheckConstraint(
                "ck_employees_employment_status",
                "employment_status IN ('PendingOnboarding', 'Active', 'Deactivated')");
            table.HasCheckConstraint(
                "ck_employees_work_email_normalized",
                "btrim(work_email) <> '' AND normalized_work_email = upper(btrim(work_email))");
            table.HasCheckConstraint(
                "ck_employees_gender",
                "gender IS NULL OR gender IN ('Female', 'Male')");
            table.HasCheckConstraint(
                "ck_employees_username_format",
                "username ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
        });
        entity.HasKey(x => x.Id).HasName("pk_employees");
        entity.Property(x => x.EmployeeNumber).HasMaxLength(32).IsRequired();
        entity.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        entity.Property(x => x.Username).HasMaxLength(80).IsRequired();
        entity.Property(x => x.WorkEmail).HasMaxLength(320).IsRequired();
        entity.Property(x => x.NormalizedWorkEmail).HasMaxLength(320).IsRequired();
        entity.Property(x => x.Gender).HasConversion<string>().HasMaxLength(16);
        entity.Property(x => x.EmploymentStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.Property(x => x.RowVersion).IsConcurrencyToken();
        entity.HasIndex(x => x.EmployeeNumber).IsUnique().HasDatabaseName("ux_employees_employee_number");
        entity.HasIndex(x => x.Username).IsUnique().HasDatabaseName("ux_employees_username");
        entity.HasIndex(x => x.NormalizedWorkEmail).IsUnique().HasDatabaseName("ux_employees_normalized_work_email");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.CreatedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employees_created_by_employee");
    }

    private static void ConfigureIdentityLinks(EntityTypeBuilder<EmployeeIdentityLink> entity)
    {
        entity.ToTable("employee_identity_links", table => table.HasCheckConstraint(
            "ck_employee_identity_links_effective_period", "unlinked_at IS NULL OR unlinked_at >= linked_at"));
        entity.HasKey(x => x.Id).HasName("pk_employee_identity_links");
        entity.Property(x => x.IdentityProvider).HasMaxLength(100).IsRequired();
        entity.Property(x => x.TenantId).HasMaxLength(200);
        entity.Property(x => x.SubjectId).HasMaxLength(500).IsRequired();
        entity.HasIndex(x => new { x.IdentityProvider, x.TenantId, x.SubjectId }).IsUnique()
            .HasFilter("unlinked_at IS NULL AND tenant_id IS NOT NULL")
            .HasDatabaseName("ux_employee_identity_links_active_provider_tenant_subject");
        entity.HasIndex(x => new { x.IdentityProvider, x.SubjectId }).IsUnique()
            .HasFilter("unlinked_at IS NULL AND tenant_id IS NULL")
            .HasDatabaseName("ux_employee_identity_links_active_provider_subject_no_tenant");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_identity_links_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.LinkedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_identity_links_linked_by_employee");
    }

    private static void ConfigureJobAssignments(EntityTypeBuilder<EmployeeJobAssignment> entity)
    {
        entity.ToTable("employee_job_assignments", table => table.HasCheckConstraint(
            "ck_employee_job_assignments_effective_period", "ended_at IS NULL OR ended_at >= started_at"));
        entity.HasKey(x => x.Id).HasName("pk_employee_job_assignments");
        entity.Property(x => x.JobTitle).HasMaxLength(200).IsRequired();
        entity.Property(x => x.ChangeReason).HasMaxLength(1000).IsRequired();
        entity.HasIndex(x => x.EmployeeId).IsUnique().HasFilter("ended_at IS NULL")
            .HasDatabaseName("ux_employee_job_assignments_active_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_job_assignments_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.AssignedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_job_assignments_assigned_by_employee");
    }

    private static void ConfigureDepartmentMemberships(EntityTypeBuilder<EmployeeDepartmentMembership> entity)
    {
        entity.ToTable("employee_department_memberships", table => table.HasCheckConstraint(
            "ck_employee_department_memberships_effective_period", "ended_at IS NULL OR ended_at >= started_at"));
        entity.HasKey(x => x.Id).HasName("pk_employee_department_memberships");
        entity.Property(x => x.ChangeReason).HasMaxLength(1000);
        entity.HasIndex(x => x.EmployeeId).IsUnique().HasFilter("ended_at IS NULL")
            .HasDatabaseName("ux_employee_department_memberships_active_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_department_memberships_employee");
        entity.HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_department_memberships_department");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.AssignedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_department_memberships_assigned_by_employee");
    }

    private static void ConfigureRoles(EntityTypeBuilder<Role> entity)
    {
        entity.ToTable("roles", table => table.HasCheckConstraint(
            "ck_roles_code_normalized",
            "btrim(code) <> '' AND normalized_code = upper(btrim(code))"));
        entity.HasKey(x => x.Id).HasName("pk_roles");
        entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
        entity.Property(x => x.NormalizedCode).HasMaxLength(64).IsRequired();
        entity.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        entity.HasIndex(x => x.NormalizedCode).IsUnique().HasDatabaseName("ux_roles_code");
        entity.HasData(
            SeedRole(FoundationReferenceData.Roles.EmployeeId, RoleCodes.Employee, "Employee"),
            SeedRole(FoundationReferenceData.Roles.HeadOfDepartmentId, RoleCodes.HeadOfDepartment, "Head of Department"),
            SeedRole(FoundationReferenceData.Roles.AdministrationId, RoleCodes.Administration, "Administration"),
            SeedRole(FoundationReferenceData.Roles.CeoId, RoleCodes.CEO, "CEO"));
    }

    private static void ConfigureRoleAssignments(EntityTypeBuilder<EmployeeRoleAssignment> entity)
    {
        var headId = FoundationReferenceData.Roles.HeadOfDepartmentId;
        var ceoId = FoundationReferenceData.Roles.CeoId;
        entity.ToTable("employee_role_assignments", table =>
        {
            table.HasCheckConstraint("ck_employee_role_assignments_effective_period", "ended_at IS NULL OR ended_at >= started_at");
            table.HasCheckConstraint("ck_employee_role_assignments_role_scope", $"(role_id = '{headId}'::uuid AND scope_department_id IS NOT NULL) OR (role_id <> '{headId}'::uuid AND scope_department_id IS NULL)");
        });
        entity.HasKey(x => x.Id).HasName("pk_employee_role_assignments");
        entity.Property(x => x.Reason).HasMaxLength(1000);
        entity.HasIndex(x => new { x.EmployeeId, x.RoleId, x.ScopeDepartmentId }).IsUnique()
            .HasFilter("ended_at IS NULL AND scope_department_id IS NOT NULL")
            .HasDatabaseName("ux_employee_role_assignments_active_scoped");
        entity.HasIndex(x => new { x.EmployeeId, x.RoleId }).IsUnique()
            .HasFilter("ended_at IS NULL AND scope_department_id IS NULL")
            .HasDatabaseName("ux_employee_role_assignments_active_unscoped");
        entity.HasIndex(x => x.RoleId).IsUnique()
            .HasFilter($"ended_at IS NULL AND role_id = '{ceoId}'::uuid")
            .HasDatabaseName("ux_employee_role_assignments_single_active_ceo");
        entity.HasIndex(x => x.ScopeDepartmentId).IsUnique()
            .HasFilter($"ended_at IS NULL AND role_id = '{headId}'::uuid")
            .HasDatabaseName("ux_employee_role_assignments_active_head_department");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_role_assignments_employee");
        entity.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_role_assignments_role");
        entity.HasOne<Department>().WithMany().HasForeignKey(x => x.ScopeDepartmentId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_role_assignments_scope_department");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.AssignedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_role_assignments_assigned_by_employee");
    }

    private static void ConfigureOrganizationalGroups(EntityTypeBuilder<OrganizationalGroup> entity)
    {
        entity.ToTable("organizational_groups", table =>
        {
            table.HasCheckConstraint(
                "ck_organizational_groups_code_normalized",
                "btrim(code) <> '' AND normalized_code = upper(btrim(code))");
            table.HasCheckConstraint(
                "ck_organizational_groups_deletion",
                "(deleted_at IS NULL AND deleted_by_employee_id IS NULL) OR " +
                "(deleted_at IS NOT NULL AND deleted_by_employee_id IS NOT NULL)");
        });
        entity.HasKey(x => x.Id).HasName("pk_organizational_groups");
        entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
        entity.Property(x => x.NormalizedCode).HasMaxLength(64).IsRequired();
        entity.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(2000);
        entity.Property(x => x.IsSystem).HasDefaultValue(false).IsRequired();
        entity.Property(x => x.RowVersion).IsConcurrencyToken();
        entity.HasIndex(x => x.NormalizedCode).IsUnique().HasDatabaseName("ux_organizational_groups_code");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.DeletedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_organizational_groups_deleted_by_employee");
        entity.HasData(new OrganizationalGroup
        {
            Id = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
            Code = OrganizationalGroupCodes.AdministrationCommittee,
            NormalizedCode = OrganizationalGroupCodes.AdministrationCommittee,
            DisplayName = "Administration Committee",
            IsActive = true,
            IsSystem = true,
            CreatedAt = FoundationReferenceData.SeededAt,
            UpdatedAt = FoundationReferenceData.SeededAt,
            RowVersion = Guid.Parse("30000000-0000-0000-0000-000000000099"),
        });
    }

    private static void ConfigurePermissions(EntityTypeBuilder<Permission> entity)
    {
        entity.ToTable("permissions", table => table.HasCheckConstraint(
            "ck_permissions_code_not_blank", "btrim(code) <> ''"));
        entity.HasKey(x => x.Code).HasName("pk_permissions");
        entity.Property(x => x.Code).HasMaxLength(100);
        entity.Property(x => x.Module).HasMaxLength(64).IsRequired();
        entity.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();
        entity.HasData(PermissionCodes.All.Select(permission => new Permission
        {
            Code = permission.Code,
            Module = permission.Module,
            DisplayName = permission.DisplayName,
            Description = permission.Description,
        }));
    }

    private static void ConfigureGroupPermissionGrants(EntityTypeBuilder<OrganizationalGroupPermissionGrant> entity)
    {
        const string table = "organizational_group_permission_grants";
        entity.ToTable(table, builder => builder.HasCheckConstraint(
            $"ck_{table}_revocation",
            "(revoked_at IS NULL AND revoked_by_employee_id IS NULL) OR " +
            "(revoked_at IS NOT NULL AND revoked_by_employee_id IS NOT NULL AND revoked_at >= granted_at)"));
        entity.HasKey(x => x.Id).HasName($"pk_{table}");
        entity.Property(x => x.PermissionCode).HasMaxLength(100).IsRequired();
        entity.HasIndex(x => new { x.OrganizationalGroupId, x.PermissionCode }).IsUnique().HasFilter("revoked_at IS NULL")
            .HasDatabaseName($"ux_{table}_active");
        entity.HasOne<OrganizationalGroup>().WithMany().HasForeignKey(x => x.OrganizationalGroupId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName($"fk_{table}_group");
        entity.HasOne<Permission>().WithMany().HasForeignKey(x => x.PermissionCode)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName($"fk_{table}_permission");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.GrantedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName($"fk_{table}_granted_by_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.RevokedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName($"fk_{table}_revoked_by_employee");
    }

    private static void ConfigureMembershipPermissionGrants(
        EntityTypeBuilder<OrganizationalGroupMembershipPermissionGrant> entity)
    {
        const string table = "organizational_group_membership_permission_grants";
        entity.ToTable(table, builder => builder.HasCheckConstraint(
            $"ck_{table}_revocation",
            "(revoked_at IS NULL AND revoked_by_employee_id IS NULL) OR " +
            "(revoked_at IS NOT NULL AND revoked_by_employee_id IS NOT NULL AND revoked_at >= granted_at)"));
        entity.HasKey(x => x.Id).HasName($"pk_{table}");
        entity.Property(x => x.PermissionCode).HasMaxLength(100).IsRequired();
        entity.HasIndex(x => new { x.OrganizationalGroupMembershipId, x.PermissionCode }).IsUnique()
            .HasFilter("revoked_at IS NULL")
            .HasDatabaseName($"ux_{table}_active");
        entity.HasOne<OrganizationalGroupMembership>().WithMany().HasForeignKey(x => x.OrganizationalGroupMembershipId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName($"fk_{table}_membership");
        entity.HasOne<Permission>().WithMany().HasForeignKey(x => x.PermissionCode)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName($"fk_{table}_permission");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.GrantedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName($"fk_{table}_granted_by_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.RevokedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName($"fk_{table}_revoked_by_employee");
    }

    private static void ConfigureOrganizationalGroupMemberships(EntityTypeBuilder<OrganizationalGroupMembership> entity)
    {
        entity.ToTable("organizational_group_memberships", table => table.HasCheckConstraint(
            "ck_organizational_group_memberships_effective_period", "ended_at IS NULL OR ended_at >= started_at"));
        entity.HasKey(x => x.Id).HasName("pk_organizational_group_memberships");
        entity.Property(x => x.Reason).HasMaxLength(1000);
        entity.HasIndex(x => new { x.OrganizationalGroupId, x.EmployeeId }).IsUnique().HasFilter("ended_at IS NULL")
            .HasDatabaseName("ux_organizational_group_memberships_active_group_employee");
        entity.HasOne<OrganizationalGroup>().WithMany().HasForeignKey(x => x.OrganizationalGroupId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_organizational_group_memberships_group");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_organizational_group_memberships_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.AssignedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_organizational_group_memberships_assigned_by_employee");
    }

    private static void ConfigureStatusHistory(EntityTypeBuilder<EmployeeStatusHistory> entity)
    {
        entity.ToTable("employee_status_history", table =>
        {
            table.HasCheckConstraint(
                "ck_employee_status_history_statuses",
                "previous_status IN ('PendingOnboarding', 'Active', 'Deactivated') AND new_status IN ('PendingOnboarding', 'Active', 'Deactivated')");
            table.HasCheckConstraint(
                "ck_employee_status_history_deactivation_reason",
                "new_status <> 'Deactivated' OR (reason IS NOT NULL AND btrim(reason) <> '')");
        });
        entity.HasKey(x => x.Id).HasName("pk_employee_status_history");
        entity.Property(x => x.PreviousStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.Property(x => x.NewStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.Property(x => x.Reason).HasMaxLength(1000);
        entity.Property(x => x.ChangedByEmployeeId).IsRequired();
        entity.HasIndex(x => x.OperationId).IsUnique().HasDatabaseName("ux_employee_status_history_operation_id");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_status_history_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.ChangedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_status_history_changed_by_employee");
    }

    private static void ConfigureEmploymentChangeSets(EntityTypeBuilder<EmploymentChangeSet> entity)
    {
        entity.ToTable("employment_change_sets", table =>
        {
            table.HasCheckConstraint(
                "ck_employment_change_sets_operation_type",
                "operation_type IN ('Hire', 'Activate', 'Deactivate', 'Reactivate', 'Promote', 'Transfer', 'RevokeDepartment', 'AssignRole', 'RevokeRole', 'CommitteeChange', 'UpdateEmployee', 'CeoHandover', 'Strike', 'RemoveStrike')");
            table.HasCheckConstraint(
                "ck_employment_change_sets_no_authentication_secrets",
                "internal.is_valid_employment_snapshot(before_snapshot) AND internal.is_valid_employment_snapshot(after_snapshot)");
        });
        entity.HasKey(x => x.Id).HasName("pk_employment_change_sets");
        entity.Property(x => x.OperationType).HasMaxLength(64).IsRequired();
        entity.Property(x => x.Reason).HasMaxLength(1000);
        entity.Property(x => x.BeforeSnapshot).HasColumnType("jsonb").IsRequired();
        entity.Property(x => x.AfterSnapshot).HasColumnType("jsonb").IsRequired();
        entity.Property(x => x.PerformedByEmployeeId).IsRequired();
        entity.HasIndex(x => x.CorrelationId).IsUnique().HasDatabaseName("ux_employment_change_sets_correlation_id");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.TargetEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employment_change_sets_target_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.PerformedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employment_change_sets_performed_by_employee");
    }

    private static void ConfigureStrikes(EntityTypeBuilder<EmployeeStrike> entity)
    {
        entity.ToTable("employee_strikes", table => table.HasCheckConstraint(
            "ck_employee_strikes_removal",
            "(removed_at IS NULL AND removed_by_employee_id IS NULL AND removal_reason IS NULL) OR " +
            "(removed_at IS NOT NULL AND removed_by_employee_id IS NOT NULL AND removal_reason IS NOT NULL)"));
        entity.HasKey(x => x.Id).HasName("pk_employee_strikes");
        entity.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        entity.Property(x => x.RemovalReason).HasMaxLength(1000);
        entity.HasIndex(x => x.EmployeeId).HasDatabaseName("ix_employee_strikes_employee_id");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_strikes_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.IssuedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_strikes_issued_by_employee");
        entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.RemovedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_employee_strikes_removed_by_employee");
    }

    private static Department SeedDepartment(Guid id, string code, string name) => new()
    {
        Id = id,
        Code = code,
        NormalizedCode = code,
        DisplayName = name,
        IsActive = true,
        CreatedAt = FoundationReferenceData.SeededAt,
        UpdatedAt = FoundationReferenceData.SeededAt,
        RowVersion = id,
    };

    private static Role SeedRole(Guid id, string code, string displayName) => new()
    {
        Id = id,
        Code = code,
        NormalizedCode = code.ToUpperInvariant(),
        DisplayName = displayName,
    };
}
