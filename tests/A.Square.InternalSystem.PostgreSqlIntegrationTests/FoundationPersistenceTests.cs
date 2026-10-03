using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class FoundationPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Migration_creates_foundation_audit_profiles_calendar_meeting_details_and_vendor_tables_with_deterministic_reference_data()
    {
        await using var database = _testDatabase.CreateDbContext();
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT table_name FROM information_schema.tables WHERE table_schema = 'internal' AND table_type = 'BASE TABLE' AND table_name <> '__ef_migrations_history' ORDER BY table_name";
        var tables = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
        {
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                tables.Add(reader.GetString(0));
            }
        }

        var foundationAndModuleTables = new[]
        {
            "calendar_entries",
            "calendar_entry_participants",
            "calendar_external_participants",
            "departments",
            "employee_department_memberships",
            "employee_identity_links",
            "employee_job_assignments",
            "employee_profiles",
            "employee_role_assignments",
            "employee_status_history",
            "employees",
            "employment_change_sets",
            "meeting_action_items",
            "meeting_decisions",
            "meeting_details",
            "meeting_discussion_points",
            "personal_notes",
            "report_attachments",
            "report_recipients",
            "reports",
            "organizational_group_memberships",
            "organizational_groups",
            "repository_file_access_audit_events",
            "repository_file_versions",
            "repository_files",
            "roles",
            "shared_audit_events",
            "stored_file_objects",
            "task_assignment_status_history",
            "task_assignments",
            "tasks",
            "vendor_contacts",
            "vendor_links",
            "vendor_service_offerings",
            "vendors",
        };
        Assert.All(foundationAndModuleTables, name => Assert.Contains(name, tables));
        Assert.Contains("website_departments", tables);
        Assert.Contains("services", tables);
        Assert.Contains("chat_conversations", tables);
        Assert.DoesNotContain("entra_role_assignment_audit_events", tables);
        Assert.Equal(3, await database.Departments.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(4, await database.Roles.CountAsync(TestContext.Current.CancellationToken));
        Assert.Single(await database.OrganizationalGroups.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(FoundationReferenceData.Departments.ItSolutionsId, await database.Departments.Where(x => x.Code == "IT_SOLUTIONS").Select(x => x.Id).SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal(FoundationReferenceData.Roles.HeadOfDepartmentId, await database.Roles.Where(x => x.Code == "HeadOfDepartment").Select(x => x.Id).SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal(FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId, await database.OrganizationalGroups.Select(x => x.Id).SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal(Guid.Parse("10000000-0000-0000-0000-000000000001"), FoundationReferenceData.Departments.ItSolutionsId);
        Assert.Equal(Guid.Parse("10000000-0000-0000-0000-000000000002"), FoundationReferenceData.Departments.MarketingId);
        Assert.Equal(Guid.Parse("10000000-0000-0000-0000-000000000003"), FoundationReferenceData.Departments.EventsId);
        Assert.Equal(Guid.Parse("20000000-0000-0000-0000-000000000001"), FoundationReferenceData.Roles.EmployeeId);
        Assert.Equal(Guid.Parse("20000000-0000-0000-0000-000000000002"), FoundationReferenceData.Roles.HeadOfDepartmentId);
        Assert.Equal(Guid.Parse("20000000-0000-0000-0000-000000000003"), FoundationReferenceData.Roles.AdministrationId);
        Assert.Equal(Guid.Parse("20000000-0000-0000-0000-000000000004"), FoundationReferenceData.Roles.CeoId);
        Assert.Equal(Guid.Parse("30000000-0000-0000-0000-000000000001"), FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId);
        Assert.Empty(await database.Employees.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await database.EmployeeIdentityLinks.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Required_named_indexes_and_constraints_exist()
    {
        await using var database = _testDatabase.CreateDbContext();
        var names = await ReadSchemaObjectNames(database);
        var required = new[]
        {
            "ux_departments_code",
            "ux_employees_employee_number",
            "ux_employees_normalized_work_email",
            "ux_employee_identity_links_active_provider_tenant_subject",
            "ux_employee_identity_links_active_provider_subject_no_tenant",
            "ux_employee_job_assignments_active_employee",
            "ux_employee_department_memberships_active_employee",
            "ux_employee_role_assignments_active_scoped",
            "ux_employee_role_assignments_active_unscoped",
            "ux_employee_role_assignments_single_active_ceo",
            "ux_employee_role_assignments_active_head_department",
            "ux_organizational_group_memberships_active_group_employee",
            "ux_employee_status_history_operation_id",
            "ux_employment_change_sets_correlation_id",
            "ck_departments_code_normalized",
            "ck_employee_role_assignments_role_scope",
            "ck_employees_work_email_normalized",
            "ck_employee_job_assignments_effective_period",
            "ck_employee_department_memberships_effective_period",
            "ck_employee_status_history_deactivation_reason",
            "ck_employment_change_sets_operation_type",
            "ck_employment_change_sets_no_authentication_secrets",
            "ck_roles_code_normalized",
            "ck_organizational_groups_code_normalized",
            "pk_permissions",
            "ck_permissions_code_not_blank",
            "ux_organizational_group_permission_grants_active",
            "ck_organizational_group_permission_grants_revocation",
            "fk_organizational_group_permission_grants_group",
            "fk_organizational_group_permission_grants_permission",
            "ux_organizational_group_membership_permission_grants_active",
            "ck_organizational_group_membership_permission_grants_revocation",
            "fk_organizational_group_membership_permission_grants_membership",
            "fk_organizational_group_membership_permission_grants_permission",
            "pk_calendar_entries",
            "ck_calendar_entries_entry_type",
            "ux_calendar_entry_participants_active_pair",
            "pk_meeting_details",
            "pk_meeting_discussion_points",
            "pk_meeting_decisions",
            "pk_meeting_action_items",
            "uq_meeting_details_calendar_entry_id",
            "ux_meeting_discussion_points_active_order",
            "ux_meeting_decisions_active_order",
            "ux_meeting_action_items_active_order",
            "ck_meeting_details_updated_at_order",
            "pk_personal_notes",
            "ck_personal_notes_chronology",
            "ix_personal_notes_owner_archived_updated_at",
            "pk_reports",
            "ck_reports_status",
            "ck_reports_lifecycle",
            "ck_reports_submission_number",
            "ix_reports_author_updated_at",
            "pk_report_recipients",
            "ck_report_recipients_review_pair",
            "ux_report_recipients_submission_reviewer",
            "pk_report_attachments",
            "ux_report_attachments_stored_object",
            "fk_report_attachments_stored_file_object",
            "fk_meeting_details_calendar_entry",
            "fk_meeting_details_recorded_by_employee",
            "fk_meeting_action_items_owner_employee",
            "pk_vendors",
            "pk_vendor_contacts",
            "pk_vendor_service_offerings",
            "pk_vendor_links",
            "ck_vendors_status",
            "ck_vendors_archive_pair",
            "ux_vendor_contacts_primary_per_vendor",
            "ix_vendor_contacts_active_vendor_id",
            "ix_vendor_service_offerings_active_vendor_id",
            "ix_vendor_links_active_vendor_id",
            "ix_vendors_archived_at",
            "ix_vendors_status_category_display_name",
            "pk_tasks",
            "pk_task_assignments",
            "pk_task_assignment_status_history",
            "ux_task_assignments_unresolved_assignee",
            "ux_task_assignment_status_history_operation",
            "fk_task_assignments_department_snapshot",
            "fk_task_assignments_replacement",
            "ix_tasks_deadline_at",
            "ix_tasks_created_by_archived_at",
            "pk_stored_file_objects",
            "pk_repository_files",
            "pk_repository_file_versions",
            "pk_repository_file_access_audit_events",
            "ak_repository_file_versions_file_id",
            "ux_repository_file_versions_number",
            "ux_repository_file_versions_stored_object",
            "fk_repository_files_current_version",
            "fk_repository_file_versions_file",
            "fk_repository_file_versions_stored_object",
            "ck_stored_file_objects_size_bytes",
            "ck_repository_files_archive_pair",
            "ck_repository_file_access_audit_outcome",
            "ix_stored_file_objects_sha256_hash",
            "ix_repository_files_archived_at_updated_at",
            "ix_repository_files_owner_archived_at",
            "ix_repository_files_archived_by_employee_id",
            "ix_repository_file_versions_file_uploaded_at",
            "ix_repository_file_versions_uploaded_by_employee_id",
            "ix_repository_file_access_audit_file_accessed_at",
            "ix_repository_file_access_audit_actor_accessed_at",
            "ix_repository_file_access_audit_version_id",
        };
        Assert.All(required, name => Assert.Contains(name, names));
        Assert.DoesNotContain("ix_calendar_entries_archived_by_employee_id", names);
        Assert.DoesNotContain("ix_calendar_entries_cancelled_by_employee_id", names);
        Assert.DoesNotContain("ix_calendar_entry_participants_added_by_employee_id", names);
        Assert.DoesNotContain("ix_calendar_entry_participants_employee_id", names);
        Assert.DoesNotContain("ix_meeting_details_recorded_by_employee_id", names);
        Assert.DoesNotContain("ix_meeting_action_items_owner_employee_id", names);
        Assert.DoesNotContain("ix_vendors_created_by_employee_id", names);
        Assert.DoesNotContain("ix_vendors_archived_by_employee_id", names);
        Assert.DoesNotContain("ix_tasks_title", names);
        Assert.DoesNotContain("ix_repository_files_id_current_version_id", names);
        // D-028: five Identity tables dropped (identity_employees, roles, employee_roles, permissions, role_permissions)
        // and shared_audit_events gained ck_shared_audit_events_actor (actor kind: employee, worker or machine client).
        // Chat additions after the regenerated migrations: reactions, Phase 1 enhancements (reply reference, unread flag),
        // pins / per-member hidden messages, and conversation settings (group picture).
        // Projects module (5 tables) plus project_id / column_id / position links on tasks, repository_files and chat_conversations.
        // Main Website panel: website_settings (pk, three checks, unique site key) plus the meeting double-booking exclusion constraint.
        // CMS access: identity_cms_opening_tokens and identity_cms_access_audit_log (pks, fk, unique token hash, checks, indexes).
        // chat_message_mentions (pk, 2 fks, 1 index).
        // +5: projects gained department_id / created_by / archived_at (ix_projects_department_id, ix_projects_archived_at,
        // ix_projects_created_by, fk_projects_department, fk_projects_created_by).
        // +2: project_board_columns gained row_version/removed_at soft-delete support (D-041 column management) -
        // ix_project_board_columns_board_sort_order replaced by the filtered ix_project_board_columns_active_sort_order
        // (net 0 for that pair) plus MachineClient secret-management additions from a concurrent session's Identity work.
        // +1: ck_website_settings_booking_horizon_days. +22: D-042 committee permissions (permissions pk + check; each
        // grant table pk, revocation check, 4 fks, 3 fk indexes and the filtered active unique index).
        // D-047 adds four tables and 36 named PK/FK/CHECK/index objects.
        Assert.Equal(883, names.Count);

        var migrationHistory = await ReadSingleTextColumn(
            database,
            "SELECT \"MigrationId\" FROM internal.__ef_migrations_history ORDER BY \"MigrationId\"");
        // D-033: main's InitialInternalFoundation plus one regenerated migration per module.
        Assert.Equal(
            [
                "20260903050237_InitialInternalFoundation",
                "20260924232612_OrganizationEmploymentOperations",
                "20260924232757_AddSharedAudit",
                "20260924232802_AddIdentity",
                "20260924232808_AddProfiles",
                "20260924232813_AddCalendar",
                "20260924232818_AddMeetingDetails",
                "20260924232823_AddTaskManagement",
                "20260924232829_AddVendorDirectory",
                "20260924232834_AddFileStorage",
                "20260924232840_AddFilesRepository",
                "20260924232845_AddServices",
                "20260924232851_AddWebsiteContentAndCms",
                "20260924232857_AddCareers",
                "20260924232903_AddWebsiteSubmissions",
                "20260924232909_AddChat",
                "20260925122533_AddMfaPendingProofTokens",
                "20260925144524_AddSessionFamilyStartedAt",
                "20260926110619_AddChatReactions",
                "20260926190017_AddChatPhase1Enhancements",
                "20260926193032_AddChatPinAndHiddenMessages",
                "20260926200557_AddChatConversationSettings",
                "20260926200808_AddProjects",
                "20260926200943_AddProjectLinkToTasks",
                "20260926201002_AddProjectLinkToRepositoryFiles",
                "20260926201028_AddProjectLinkToChatConversations",
                "20260926231306_AddWebsiteSettingsAndMeetingSlotGuard",
                "20260926235444_AddChatEmojiReactions",
                "20260927001812_HardenProjectsSchema",
                "20260927003929_AddCmsAccessTokens",
                "20260927145330_AddChatMentions",
                "20260927160347_AddProjectOwnershipAndArchiving",
                "20260928093648_AddProjectBoardColumnManagement",
                "20260928095048_ExtendMachineClientForSecretManagement",
                "20260928161257_AddWebsiteBookingHorizon",
                "20260929134114_AddCommitteePermissions",
                "20261001012738_AddChatNotificationPreferences",
                "20261002020128_AddCareersManagementPermission",
                "20261002025953_AddReportsAndPrivateNotes",
                "20261002193015_ExtendReportRecipientCascade",
            ],
            migrationHistory);

        var enforcementNames = await ReadSingleTextColumn(
            database,
            "SELECT proname FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE n.nspname = 'internal' UNION SELECT tgname FROM pg_trigger t JOIN pg_class c ON c.oid = t.tgrelid JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'internal' AND NOT t.tgisinternal");
        Assert.Contains("enforce_head_department_membership", enforcementNames);
        Assert.Contains("is_valid_employment_snapshot", enforcementNames);
        Assert.Contains("prevent_foundation_audit_mutation", enforcementNames);
        Assert.Contains("prevent_shared_audit_mutation", enforcementNames);
        Assert.Contains("trg_employee_role_assignments_head_membership", enforcementNames);
        Assert.Contains("trg_employee_department_memberships_protect_active_head", enforcementNames);
        Assert.Contains("trg_employee_role_assignments_serialize_head_membership", enforcementNames);
        Assert.Contains("trg_employee_department_memberships_serialize_active_head", enforcementNames);
        Assert.Contains("trg_employee_status_history_append_only", enforcementNames);
        Assert.Contains("trg_employment_change_sets_append_only", enforcementNames);
        Assert.Contains("trg_shared_audit_events_append_only", enforcementNames);
        Assert.Equal(39, enforcementNames.Count);

        var statementLevelSerializationTriggers = await ReadSingleTextColumn(
            database,
            "SELECT tgname FROM pg_trigger t JOIN pg_class c ON c.oid = t.tgrelid JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'internal' AND NOT t.tgisinternal AND (t.tgtype & 1) = 0 ORDER BY tgname");
        Assert.Equal(
            ["trg_employee_department_memberships_serialize_active_head", "trg_employee_role_assignments_serialize_head_membership"],
            statementLevelSerializationTriggers);

        var safeSearchPaths = await ReadSingleTextColumn(
            database,
            "SELECT unnest(proconfig) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE n.nspname = 'internal' AND proname IN ('enforce_head_department_membership', 'is_valid_employment_snapshot', 'prevent_foundation_audit_mutation', 'prevent_shared_audit_mutation')");
        Assert.Equal(
            ["search_path=pg_catalog", "search_path=pg_catalog", "search_path=pg_catalog", "search_path=pg_catalog"],
            safeSearchPaths.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Active_job_and_department_assignments_are_unique_but_ended_history_is_preserved()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.EmployeeJobAssignments.Add(NewJob(employee.Id, employee.Id, "Engineer"));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeJobAssignments.Add(NewJob(employee.Id, employee.Id, "Architect"));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.EmployeeDepartmentMemberships.Add(NewDepartmentMembership(employee.Id, employee.Id));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeDepartmentMemberships.Add(NewDepartmentMembership(employee.Id, employee.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        var currentJob = await database.EmployeeJobAssignments.SingleAsync(x => x.EmployeeId == employee.Id, TestContext.Current.CancellationToken);
        currentJob.EndedAt = currentJob.StartedAt.AddDays(1);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeJobAssignments.Add(NewJob(employee.Id, employee.Id, "Architect"));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, await database.EmployeeJobAssignments.CountAsync(x => x.EmployeeId == employee.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Role_scope_single_ceo_and_single_head_constraints_are_database_enforced()
    {
        await using var database = _testDatabase.CreateDbContext();
        var first = NewEmployee();
        var second = NewEmployee();
        database.Employees.AddRange(first, second);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.EmployeeRoleAssignments.Add(NewRole(first.Id, first.Id, FoundationReferenceData.Roles.EmployeeId, FoundationReferenceData.Departments.ItSolutionsId));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.EmployeeRoleAssignments.Add(NewRole(first.Id, first.Id, FoundationReferenceData.Roles.HeadOfDepartmentId, null));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.EmployeeRoleAssignments.Add(NewRole(first.Id, first.Id, FoundationReferenceData.Roles.EmployeeId, null));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeRoleAssignments.Add(NewRole(first.Id, first.Id, FoundationReferenceData.Roles.EmployeeId, null));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.EmployeeRoleAssignments.Add(NewRole(first.Id, first.Id, FoundationReferenceData.Roles.CeoId, null));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeRoleAssignments.Add(NewRole(second.Id, first.Id, FoundationReferenceData.Roles.CeoId, null));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.EmployeeDepartmentMemberships.AddRange(
            NewDepartmentMembership(first.Id, first.Id),
            NewDepartmentMembership(second.Id, first.Id));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.EmployeeRoleAssignments.Add(NewRole(first.Id, first.Id, FoundationReferenceData.Roles.HeadOfDepartmentId, FoundationReferenceData.Departments.EventsId));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.EmployeeRoleAssignments.Add(NewRole(first.Id, first.Id, FoundationReferenceData.Roles.HeadOfDepartmentId, FoundationReferenceData.Departments.ItSolutionsId));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<PostgresException>(() => database.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM internal.employee_department_memberships WHERE employee_id = {first.Id} AND ended_at IS NULL",
            TestContext.Current.CancellationToken));

        database.EmployeeRoleAssignments.Add(NewRole(second.Id, first.Id, FoundationReferenceData.Roles.HeadOfDepartmentId, FoundationReferenceData.Departments.ItSolutionsId));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        var supportingMembership = await database.EmployeeDepartmentMemberships.SingleAsync(x => x.EmployeeId == first.Id, TestContext.Current.CancellationToken);
        supportingMembership.EndedAt = supportingMembership.StartedAt.AddDays(1);
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        var headAssignment = await database.EmployeeRoleAssignments.SingleAsync(
            assignment =>
                assignment.EmployeeId == first.Id &&
                assignment.RoleId == FoundationReferenceData.Roles.HeadOfDepartmentId &&
                assignment.EndedAt == null,
            TestContext.Current.CancellationToken);
        headAssignment.EndedAt = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        supportingMembership = await database.EmployeeDepartmentMemberships.SingleAsync(
            membership => membership.EmployeeId == first.Id && membership.EndedAt == null,
            TestContext.Current.CancellationToken);
        supportingMembership.EndedAt = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.EmployeeRoleAssignments.Add(NewRole(second.Id, first.Id, FoundationReferenceData.Roles.HeadOfDepartmentId, FoundationReferenceData.Departments.ItSolutionsId));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Single(await database.EmployeeRoleAssignments.Where(
            assignment => assignment.RoleId == FoundationReferenceData.Roles.HeadOfDepartmentId && assignment.EndedAt == null)
            .ToListAsync(TestContext.Current.CancellationToken));
        Assert.True(await database.EmployeeRoleAssignments.AnyAsync(
            assignment => assignment.EmployeeId == first.Id &&
                          assignment.RoleId == FoundationReferenceData.Roles.HeadOfDepartmentId &&
                          assignment.EndedAt != null,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Role_and_committee_membership_have_independent_lifecycles_and_active_membership_is_unique()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeRoleAssignments.Add(NewRole(employee.Id, employee.Id, FoundationReferenceData.Roles.AdministrationId, null));
        database.OrganizationalGroupMemberships.Add(NewCommitteeMembership(employee.Id, employee.Id));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.OrganizationalGroupMemberships.Add(NewCommitteeMembership(employee.Id, employee.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        var membership = await database.OrganizationalGroupMemberships.SingleAsync(x => x.EmployeeId == employee.Id, TestContext.Current.CancellationToken);
        membership.EndedAt = membership.StartedAt.AddDays(1);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.True(await database.EmployeeRoleAssignments.AnyAsync(x => x.EmployeeId == employee.Id && x.EndedAt == null, TestContext.Current.CancellationToken));
        Assert.False(await database.OrganizationalGroupMemberships.AnyAsync(x => x.EmployeeId == employee.Id && x.EndedAt == null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Restrictive_foreign_keys_and_optimistic_concurrency_preserve_records()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeJobAssignments.Add(NewJob(employee.Id, employee.Id, "Engineer", ended: true));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<PostgresException>(() => database.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM internal.employees WHERE id = {employee.Id}", TestContext.Current.CancellationToken));

        await using var first = _testDatabase.CreateDbContext();
        await using var second = _testDatabase.CreateDbContext();
        var firstDepartment = await first.Departments.SingleAsync(x => x.Id == FoundationReferenceData.Departments.MarketingId, TestContext.Current.CancellationToken);
        var secondDepartment = await second.Departments.SingleAsync(x => x.Id == FoundationReferenceData.Departments.MarketingId, TestContext.Current.CancellationToken);
        firstDepartment.DisplayName = $"Marketing {Guid.NewGuid():N}";
        secondDepartment.DisplayName = $"Marketing {Guid.NewGuid():N}";
        await first.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Active_external_identity_is_unique_and_unlinked_history_is_retained()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeIdentityLinks.Add(NewIdentityLink(employee.Id));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.EmployeeIdentityLinks.Add(NewIdentityLink(employee.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        var existing = await database.EmployeeIdentityLinks.SingleAsync(x => x.EmployeeId == employee.Id, TestContext.Current.CancellationToken);
        existing.UnlinkedAt = existing.LinkedAt.AddMinutes(1);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeIdentityLinks.Add(NewIdentityLink(employee.Id));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, await database.EmployeeIdentityLinks.CountAsync(x => x.EmployeeId == employee.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Employment_snapshots_are_generated_from_the_allowlisted_type()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmploymentChangeSets.Add(new EmploymentChangeSet(
            Guid.NewGuid(),
            employee.Id,
            "Hire",
            employee.Id,
            "Test",
            new EmploymentAuditSnapshot(),
            new EmploymentAuditSnapshot(DisplayName: "Test Employee", RoleCodes: ["Employee"]),
            Guid.NewGuid(),
            DateTimeOffset.UtcNow));

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var stored = await database.EmploymentChangeSets.SingleAsync(
            changeSet => changeSet.TargetEmployeeId == employee.Id,
            TestContext.Current.CancellationToken);
        Assert.Equal("{\"schema_version\":1,\"display_name\":\"Test Employee\",\"role_codes\":[\"Employee\"]}", stored.AfterSnapshot);
    }

    private static async Task<HashSet<string>> ReadSchemaObjectNames(A.Square.InternalSystem.Persistence.InternalSystemDbContext database)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT indexname FROM pg_indexes WHERE schemaname = 'internal' AND tablename <> '__ef_migrations_history' UNION SELECT c.conname FROM pg_constraint c JOIN pg_namespace n ON n.oid = c.connamespace JOIN pg_class r ON r.oid = c.conrelid WHERE n.nspname = 'internal' AND r.relname <> '__ef_migrations_history'";
        var result = new HashSet<string>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }

    private static async Task<List<string>> ReadSingleTextColumn(
        A.Square.InternalSystem.Persistence.InternalSystemDbContext database,
        string sql)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var result = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }

    private static Employee NewEmployee() => new()
    {
        Id = Guid.NewGuid(),
        EmployeeNumber = Guid.NewGuid().ToString("N"),
        DisplayName = "Test Employee",
        WorkEmail = $"{Guid.NewGuid():N}@example.test",
        EmploymentStatus = EmploymentStatus.Active,
        HiredAt = DateTimeOffset.UtcNow,
        ActivatedAt = DateTimeOffset.UtcNow,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static EmployeeJobAssignment NewJob(Guid employeeId, Guid actorId, string title, bool ended = false)
    {
        var started = DateTimeOffset.UtcNow;
        return new EmployeeJobAssignment { Id = Guid.NewGuid(), EmployeeId = employeeId, JobTitle = title, StartedAt = started, EndedAt = ended ? started.AddDays(1) : null, ChangeReason = "Test", AssignedByEmployeeId = actorId, CreatedAt = started };
    }

    private static EmployeeDepartmentMembership NewDepartmentMembership(Guid employeeId, Guid actorId) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeId = employeeId,
        DepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
        StartedAt = DateTimeOffset.UtcNow,
        AssignedByEmployeeId = actorId,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static EmployeeRoleAssignment NewRole(Guid employeeId, Guid actorId, Guid roleId, Guid? departmentId) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeId = employeeId,
        RoleId = roleId,
        ScopeDepartmentId = departmentId,
        StartedAt = DateTimeOffset.UtcNow,
        AssignedByEmployeeId = actorId,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static OrganizationalGroupMembership NewCommitteeMembership(Guid employeeId, Guid actorId) => new()
    {
        Id = Guid.NewGuid(),
        OrganizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
        EmployeeId = employeeId,
        StartedAt = DateTimeOffset.UtcNow,
        AssignedByEmployeeId = actorId,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static EmployeeIdentityLink NewIdentityLink(Guid employeeId) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeId = employeeId,
        IdentityProvider = "test-provider",
        TenantId = "test-tenant",
        SubjectId = employeeId.ToString("N"),
        LinkedAt = DateTimeOffset.UtcNow,
    };
}
