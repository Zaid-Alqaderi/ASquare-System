using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.TaskManagement.Application;
using A.Square.InternalSystem.TaskManagement.Domain;

namespace A.Square.InternalSystem.TaskManagement.UnitTests;

public sealed class TaskDomainTransitionTests
{
    [Fact]
    public void Assignment_follows_accept_start_complete_path()
    {
        var assignment = NewAssignment();
        var now = DateTimeOffset.Parse("2026-09-20T12:00:00Z");
        assignment.Accept(now);
        Assert.Equal(TaskAssignmentStatuses.Accepted, assignment.Status);
        assignment.Start(now.AddMinutes(1));
        Assert.Equal(TaskAssignmentStatuses.InProgress, assignment.Status);
        assignment.Complete(now.AddMinutes(2));
        Assert.Equal(TaskAssignmentStatuses.Completed, assignment.Status);
        Assert.Throws<TaskDomainException>(() => assignment.Complete(now.AddMinutes(3)));
    }

    [Fact]
    public void Reject_requires_reason_and_blocks_invalid_transitions()
    {
        var assignment = NewAssignment();
        Assert.Throws<TaskDomainException>(() => assignment.Reject(" ", DateTimeOffset.UtcNow));
        assignment.Reject("Blocked", DateTimeOffset.UtcNow);
        Assert.Equal(TaskAssignmentStatuses.Rejected, assignment.Status);
        Assert.Throws<TaskDomainException>(() => assignment.Accept(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Withdraw_and_replace_forbid_terminal_statuses()
    {
        var assignment = NewAssignment();
        assignment.Accept(DateTimeOffset.UtcNow);
        assignment.Start(DateTimeOffset.UtcNow);
        assignment.Complete(DateTimeOffset.UtcNow);
        Assert.Throws<TaskDomainException>(() => assignment.Withdraw(Guid.NewGuid(), DateTimeOffset.UtcNow));
        Assert.Throws<TaskDomainException>(() => assignment.ReplaceWith(Guid.NewGuid()));
    }

    [Fact]
    public void Derived_completion_blocked_by_unresolved_rejection()
    {
        var task = NewTask();
        var rejected = NewAssignment(task.Id);
        rejected.Reject("no", DateTimeOffset.UtcNow);
        var completed = NewAssignment(task.Id);
        completed.Accept(DateTimeOffset.UtcNow);
        completed.Start(DateTimeOffset.UtcNow);
        completed.Complete(DateTimeOffset.UtcNow);
        task.Assignments.Add(rejected);
        task.Assignments.Add(completed);
        Assert.Equal(
            TaskWorkflowStatuses.Rejected,
            TaskDerivedStatus.CalculateWorkflow(task, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Archive_requires_terminal_cancelled_or_completed()
    {
        var task = NewTask();
        task.Assignments.Add(NewAssignment(task.Id));
        Assert.False(task.TryArchive(Guid.NewGuid(), DateTimeOffset.UtcNow, out var error));
        Assert.Contains("cancelled or fully completed", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Cancel_when_already_cancelled_returns_early()
    {
        var task = NewTask();
        var actor = Guid.NewGuid();
        var firstAt = DateTimeOffset.Parse("2026-09-20T12:00:00Z");
        task.Cancel(actor, firstAt);
        Assert.True(task.IsCancelled);
        Assert.Equal(firstAt, task.CancelledAt);
        Assert.Equal(actor, task.CancelledByEmployeeId);

        task.Cancel(Guid.NewGuid(), firstAt.AddHours(1));
        Assert.Equal(firstAt, task.CancelledAt);
        Assert.Equal(actor, task.CancelledByEmployeeId);
        Assert.Equal(firstAt, task.UpdatedAt);
    }

    [Fact]
    public void CountUnresolved_marks_final_assignment_for_withdraw_guard()
    {
        var task = NewTask();
        var only = NewAssignment(task.Id);
        task.Assignments.Add(only);
        Assert.Equal(1, TaskDerivedStatus.CountUnresolvedAssignments(task));

        only.Accept(DateTimeOffset.UtcNow);
        only.Start(DateTimeOffset.UtcNow);
        only.Complete(DateTimeOffset.UtcNow);
        Assert.Equal(0, TaskDerivedStatus.CountUnresolvedAssignments(task));

        var unresolved = NewAssignment(task.Id);
        var withdrawn = NewAssignment(task.Id);
        withdrawn.Withdraw(Guid.NewGuid(), DateTimeOffset.UtcNow);
        task.Assignments.Add(unresolved);
        task.Assignments.Add(withdrawn);
        Assert.Equal(1, TaskDerivedStatus.CountUnresolvedAssignments(task));
    }

    [Fact]
    public void Optional_description_and_nullable_department_snapshot_are_preserved()
    {
        var task = NewTask(description: null);
        Assert.Null(task.Description);
        var assignment = new TaskAssignment(
            Guid.NewGuid(),
            task.Id,
            Guid.NewGuid(),
            assigneeDepartmentIdSnapshot: null,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Guid.NewGuid());
        Assert.Null(assignment.AssigneeDepartmentIdSnapshot);
    }

    [Fact]
    public void Assignee_department_snapshot_is_immutable_after_construction()
    {
        var departmentId = WellKnownDepartmentIds.Marketing;
        var assignment = new TaskAssignment(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            departmentId,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Guid.NewGuid());
        Assert.Equal(departmentId, assignment.AssigneeDepartmentIdSnapshot);
        Assert.Null(typeof(TaskAssignment)
            .GetProperty(nameof(TaskAssignment.AssigneeDepartmentIdSnapshot))!
            .GetSetMethod());
    }

    private static TaskItem NewTask(string? description = "Details") =>
        new(
            Guid.NewGuid(),
            "Title",
            description,
            TaskPriorities.Normal,
            DateTimeOffset.Parse("2026-09-30T12:00:00Z"),
            "Etc/UTC",
            Guid.NewGuid(),
            DateTimeOffset.Parse("2026-09-20T12:00:00Z"),
            Guid.NewGuid());

    private static TaskAssignment NewAssignment(Guid? taskId = null) =>
        new(
            Guid.NewGuid(),
            taskId ?? Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Guid.NewGuid());
}

public sealed class TaskAuthorizationTests
{
    [Fact]
    public void Head_manage_requires_all_non_null_snapshots_in_scope()
    {
        var headDept = WellKnownDepartmentIds.ItSolutions;
        var head = Caller(
            roleCode: "HeadOfDepartment",
            scopeDepartmentId: headDept);
        Assert.True(TaskManagementAuthorization.CanManageTask(head, [headDept, headDept]));
        Assert.False(TaskManagementAuthorization.CanManageTask(head, [headDept, null]));
        Assert.False(TaskManagementAuthorization.CanManageTask(head, [headDept, Guid.NewGuid()]));
    }

    [Fact]
    public void Head_can_view_personal_assignment_even_with_null_snapshot()
    {
        var employeeId = Guid.NewGuid();
        var head = Caller(
            employeeId,
            roleCode: "HeadOfDepartment",
            scopeDepartmentId: Guid.NewGuid());
        Assert.True(TaskManagementAuthorization.CanViewTask(
            head,
            Guid.NewGuid(),
            [(employeeId, null)]));
    }

    [Fact]
    public void Committee_membership_alone_grants_no_authority()
    {
        var caller = new CurrentEmployeeAuthorizationContext(
            Guid.NewGuid(),
            "Active",
            Guid.NewGuid(),
            ImmutableArray<ActiveRoleGrant>.Empty,
            [new ActiveOrganizationalGroup(Guid.NewGuid(), "ADMINISTRATION_COMMITTEE")]);
        Assert.False(TaskManagementAuthorization.CanCreateAsManager(caller));
        Assert.False(TaskManagementAuthorization.CanManageTask(caller, [Guid.NewGuid()]));
    }

    [Fact]
    public void Cancel_is_creator_or_ceo_only()
    {
        var creatorId = Guid.NewGuid();
        var creator = Caller(creatorId);
        var ceo = Caller(roleCode: "CEO");
        var admin = Caller(roleCode: "Administration");
        Assert.True(TaskManagementAuthorization.CanCancelTask(creator, creatorId));
        Assert.True(TaskManagementAuthorization.CanCancelTask(ceo, creatorId));
        Assert.False(TaskManagementAuthorization.CanCancelTask(admin, creatorId));
        Assert.True(TaskManagementAuthorization.CanCancelTask(admin, admin.EmployeeId));
    }

    [Fact]
    public void Inactive_ceo_cannot_view_or_create()
    {
        var ceo = Caller(roleCode: "CEO", employmentStatus: "Deactivated");
        Assert.False(TaskManagementAuthorization.IsActive(ceo));
        Assert.False(TaskManagementAuthorization.CanCreateAsManager(ceo));
        Assert.False(TaskManagementAuthorization.CanViewTask(
            ceo,
            Guid.NewGuid(),
            [(Guid.NewGuid(), Guid.NewGuid())]));
        Assert.False(TaskManagementAuthorization.CanManageTask(ceo, [Guid.NewGuid()]));
        Assert.False(TaskManagementAuthorization.CanCancelTask(ceo, Guid.NewGuid()));
        // LoadVisibleTaskIdsAsync fails closed on !IsActive; covered by Functional inactive list + PG list empty path.
    }

    [Fact]
    public void Inactive_global_administration_cannot_view_or_create()
    {
        var admin = Caller(roleCode: "Administration", employmentStatus: "Deactivated");
        Assert.False(TaskManagementAuthorization.IsActive(admin));
        Assert.False(TaskManagementAuthorization.CanCreateAsManager(admin));
        Assert.False(TaskManagementAuthorization.CanViewTask(
            admin,
            Guid.NewGuid(),
            [(Guid.NewGuid(), Guid.NewGuid())]));
        Assert.False(TaskManagementAuthorization.CanAssignAnyActiveEmployee(admin));
    }

    private static CurrentEmployeeAuthorizationContext Caller(
        Guid? employeeId = null,
        string roleCode = "Employee",
        Guid? scopeDepartmentId = null,
        string employmentStatus = "Active") =>
        new(
            employeeId ?? Guid.NewGuid(),
            employmentStatus,
            scopeDepartmentId,
            [new ActiveRoleGrant(roleCode, scopeDepartmentId)],
            ImmutableArray<ActiveOrganizationalGroup>.Empty);
}

public sealed class TaskFieldNormalizationTests
{
    [Theory]
    [InlineData("2026-09-20T09:00:00Z", "2026-09-20T09:00:00.0000000+00:00")]
    [InlineData("2026-09-20T12:00:00+03:00", "2026-09-20T09:00:00.0000000+00:00")]
    [InlineData("2026-09-20T06:00:00-03:00", "2026-09-20T09:00:00.0000000+00:00")]
    public void Deadline_normalizes_offset_aware_instants_to_utc(string input, string expectedUtc)
    {
        Assert.True(TaskManagementFieldNormalization.TryParseRfc3339UtcInstant(
            input,
            "deadlineAt",
            out var instant,
            out _));
        Assert.Equal(DateTimeOffset.Parse(expectedUtc), instant);
    }

    [Fact]
    public void Offset_less_deadline_is_rejected()
    {
        Assert.False(TaskManagementFieldNormalization.TryParseRfc3339UtcInstant(
            "2026-09-20T09:00:00",
            "deadlineAt",
            out _,
            out var error));
        Assert.Contains("RFC 3339", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Time_zone_id_does_not_shift_instant()
    {
        Assert.True(TaskManagementFieldNormalization.TryParseRfc3339UtcInstant(
            "2026-09-20T09:00:00Z",
            "deadlineAt",
            out var instant,
            out _));
        Assert.True(TaskManagementFieldNormalization.TryNormalizeIanaTimeZoneId(
            "Asia/Riyadh",
            out var zone,
            out _));
        Assert.Equal("Asia/Riyadh", zone);
        Assert.Equal(DateTimeOffset.Parse("2026-09-20T09:00:00Z"), instant);
    }
}

public sealed class TaskAuditSnapshotTests
{
    [Fact]
    public void Safe_snapshots_exclude_sensitive_text()
    {
        var task = new TaskItem(
            Guid.NewGuid(),
            "Secret Title",
            "Secret Description",
            TaskPriorities.High,
            DateTimeOffset.UtcNow.AddDays(1),
            "Etc/UTC",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Guid.NewGuid());
        var assignment = new TaskAssignment(
            Guid.NewGuid(),
            task.Id,
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Guid.NewGuid());
        assignment.Reject("Sensitive rejection", DateTimeOffset.UtcNow);
        task.Assignments.Add(assignment);

        using var taskSnapshot = TaskManagementAuditSnapshots.BuildSafeTaskSnapshot(task, DateTimeOffset.UtcNow);
        using var assignmentSnapshot = TaskManagementAuditSnapshots.BuildSafeAssignmentSnapshot(assignment, task.Id);
        var taskJson = taskSnapshot.RootElement.GetRawText();
        var assignmentJson = assignmentSnapshot.RootElement.GetRawText();
        Assert.DoesNotContain("Secret Title", taskJson, StringComparison.Ordinal);
        Assert.DoesNotContain("Secret Description", taskJson, StringComparison.Ordinal);
        Assert.DoesNotContain("Sensitive rejection", assignmentJson, StringComparison.Ordinal);
        Assert.True(taskSnapshot.RootElement.GetProperty("has_description").GetBoolean());
        Assert.True(assignmentSnapshot.RootElement.GetProperty("has_rejection_reason").GetBoolean());
    }
}
