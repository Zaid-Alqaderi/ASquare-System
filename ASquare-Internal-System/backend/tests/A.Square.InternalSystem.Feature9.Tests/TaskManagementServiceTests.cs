using A.Square.InternalSystem.Modules.Tasks.Application;
using A.Square.InternalSystem.Modules.Tasks.Domain;

namespace A.Square.InternalSystem.Feature9.Tests;

public sealed class TaskManagementServiceTests
{
    private static readonly Guid ChiefExecutiveOfficerId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid AdministratorId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid HeadId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid EmployeeAId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid EmployeeBId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid DepartmentAId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid DepartmentBId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset Now = new(2026, 8, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Regular_employee_sees_only_tasks_assigned_to_that_employee()
    {
        var (service, _, _) = CreateService();
        await CreateAsync(service, ChiefExecutiveOfficerId, EmployeeAId);
        await CreateAsync(service, ChiefExecutiveOfficerId, EmployeeBId);

        var visible = await service.ListAsync(EmployeeAId, includeArchived: false, cancellationToken: CancellationToken.None);

        Assert.Single(visible);
        Assert.Equal(EmployeeAId, Assert.Single(visible[0].Assignments).AssigneeEmployeeId);
    }

    [Fact]
    public async Task Head_sees_department_tasks_with_complete_assignee_list_but_cannot_manage_cross_department_tasks()
    {
        var (service, _, _) = CreateService();
        var task = await CreateAsync(service, ChiefExecutiveOfficerId, EmployeeAId, EmployeeBId);

        var visible = await service.ListAsync(HeadId, includeArchived: false, cancellationToken: CancellationToken.None);
        Assert.Contains(visible, item => item.Id == task.Id && item.Assignments.Count == 2);

        await Assert.ThrowsAsync<TaskAccessDeniedException>(() => service.UpdateAsync(
            new UpdateTaskCommand(
                HeadId,
                task.Id,
                task.RowVersion,
                "Changed",
                task.Description,
                task.Priority,
                task.DeadlineAt,
                task.TimeZoneId,
                Guid.NewGuid()),
            CancellationToken.None));
    }

    [Fact]
    public async Task Head_can_create_only_for_active_employees_in_their_department()
    {
        var (service, _, _) = CreateService();

        var task = await CreateAsync(service, HeadId, EmployeeAId);
        Assert.Equal(EmployeeAId, Assert.Single(task.Assignments).AssigneeEmployeeId);

        await Assert.ThrowsAsync<TaskAccessDeniedException>(() => CreateAsync(service, HeadId, EmployeeBId));
    }

    [Fact]
    public async Task Only_assignee_can_progress_and_all_active_assignments_are_required_for_completion()
    {
        var (service, repository, _) = CreateService();
        var task = await CreateAsync(service, ChiefExecutiveOfficerId, EmployeeAId, EmployeeBId);
        var assignmentA = task.Assignments.Single(item => item.AssigneeEmployeeId == EmployeeAId);
        var assignmentB = task.Assignments.Single(item => item.AssigneeEmployeeId == EmployeeBId);

        await Assert.ThrowsAsync<TaskAccessDeniedException>(() => service.AcceptAsync(
            new AcceptTaskAssignmentCommand(EmployeeBId, task.Id, assignmentA.Id, assignmentA.RowVersion, Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None));
        var acceptedA = await service.AcceptAsync(
            new AcceptTaskAssignmentCommand(EmployeeAId, task.Id, assignmentA.Id, assignmentA.RowVersion, Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);
        var startedA = await service.StartAsync(
            new StartTaskAssignmentCommand(EmployeeAId, task.Id, assignmentA.Id, acceptedA.Assignments.Single(item => item.Id == assignmentA.Id).RowVersion, Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);
        var completedA = await service.CompleteAsync(
            new CompleteTaskAssignmentCommand(EmployeeAId, task.Id, assignmentA.Id, startedA.Assignments.Single(item => item.Id == assignmentA.Id).RowVersion, Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);
        Assert.NotEqual(TaskWorkflowStatus.Completed, completedA.WorkflowStatus);

        var acceptedB = await service.AcceptAsync(
            new AcceptTaskAssignmentCommand(EmployeeBId, task.Id, assignmentB.Id, assignmentB.RowVersion, Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);
        var startedB = await service.StartAsync(
            new StartTaskAssignmentCommand(EmployeeBId, task.Id, assignmentB.Id, acceptedB.Assignments.Single(item => item.Id == assignmentB.Id).RowVersion, Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);
        var completedB = await service.CompleteAsync(
            new CompleteTaskAssignmentCommand(EmployeeBId, task.Id, assignmentB.Id, startedB.Assignments.Single(item => item.Id == assignmentB.Id).RowVersion, Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal(TaskWorkflowStatus.Completed, completedB.WorkflowStatus);
        Assert.Equal(TaskTimelineStatus.CompletedOnTime, completedB.TimelineStatus);
        Assert.Equal(6, repository.Histories.Count);
    }

    [Fact]
    public async Task Rejection_requires_a_reason_and_creator_can_replace_the_assignment()
    {
        var (service, _, _) = CreateService();
        var task = await CreateAsync(service, ChiefExecutiveOfficerId, EmployeeAId);
        var assignment = Assert.Single(task.Assignments);

        await Assert.ThrowsAsync<TaskValidationException>(() => service.RejectAsync(
            new RejectTaskAssignmentCommand(EmployeeAId, task.Id, assignment.Id, assignment.RowVersion, " ", Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None));
        var rejected = await service.RejectAsync(
            new RejectTaskAssignmentCommand(EmployeeAId, task.Id, assignment.Id, assignment.RowVersion, "Capacity unavailable", Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        var replaced = await service.ReplaceAsync(
            new ReplaceTaskAssignmentCommand(
                ChiefExecutiveOfficerId,
                task.Id,
                assignment.Id,
                rejected.Assignments.Single(item => item.Id == assignment.Id).RowVersion,
                EmployeeBId,
                Guid.NewGuid(),
                Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal(TaskAssignmentStatus.Replaced, replaced.Assignments.Single(item => item.Id == assignment.Id).Status);
        Assert.Contains(replaced.Assignments, item => item.AssigneeEmployeeId == EmployeeBId && item.Status == TaskAssignmentStatus.PendingAcceptance);
    }

    [Fact]
    public async Task Cancellation_is_limited_to_the_original_creator_or_CEO()
    {
        var (service, _, _) = CreateService();
        var task = await CreateAsync(service, HeadId, EmployeeAId);

        await Assert.ThrowsAsync<TaskAccessDeniedException>(() => service.CancelAsync(
            new CancelTaskCommand(AdministratorId, task.Id, task.RowVersion, Guid.NewGuid()),
            CancellationToken.None));

        var cancelled = await service.CancelAsync(
            new CancelTaskCommand(HeadId, task.Id, task.RowVersion, Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal(TaskWorkflowStatus.Cancelled, cancelled.WorkflowStatus);
        Assert.Equal(HeadId, cancelled.CancelledByEmployeeId);
    }

    [Fact]
    public async Task Completed_task_cannot_be_cancelled()
    {
        var (service, _, _) = CreateService();
        var task = await CreateAsync(service, ChiefExecutiveOfficerId, EmployeeAId);
        var assignment = Assert.Single(task.Assignments);

        var accepted = await service.AcceptAsync(
            new AcceptTaskAssignmentCommand(
                EmployeeAId,
                task.Id,
                assignment.Id,
                assignment.RowVersion,
                Guid.NewGuid(),
                Guid.NewGuid()),
            CancellationToken.None);
        var acceptedAssignment = Assert.Single(accepted.Assignments);
        var started = await service.StartAsync(
            new StartTaskAssignmentCommand(
                EmployeeAId,
                task.Id,
                assignment.Id,
                acceptedAssignment.RowVersion,
                Guid.NewGuid(),
                Guid.NewGuid()),
            CancellationToken.None);
        var startedAssignment = Assert.Single(started.Assignments);
        var completed = await service.CompleteAsync(
            new CompleteTaskAssignmentCommand(
                EmployeeAId,
                task.Id,
                assignment.Id,
                startedAssignment.RowVersion,
                Guid.NewGuid(),
                Guid.NewGuid()),
            CancellationToken.None);

        await Assert.ThrowsAsync<TaskDomainException>(() => service.CancelAsync(
            new CancelTaskCommand(
                ChiefExecutiveOfficerId,
                completed.Id,
                completed.RowVersion,
                Guid.NewGuid()),
            CancellationToken.None));

        Assert.Null((await service.GetAsync(
            ChiefExecutiveOfficerId,
            completed.Id,
            includeArchived: false,
            cancellationToken: CancellationToken.None)).CancelledAt);
    }

    [Fact]
    public async Task Assignment_operation_is_idempotent_before_row_version_validation_on_retry()
    {
        var (service, repository, _) = CreateService();
        var task = await CreateAsync(service, ChiefExecutiveOfficerId, EmployeeAId);
        var assignment = Assert.Single(task.Assignments);
        var operationId = Guid.NewGuid();

        var first = await service.AcceptAsync(
            new AcceptTaskAssignmentCommand(EmployeeAId, task.Id, assignment.Id, assignment.RowVersion, operationId, Guid.NewGuid()),
            CancellationToken.None);
        var second = await service.AcceptAsync(
            new AcceptTaskAssignmentCommand(EmployeeAId, task.Id, assignment.Id, assignment.RowVersion, operationId, Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal(first.Assignments.Single().RowVersion, second.Assignments.Single().RowVersion);
        Assert.Single(repository.Histories);
    }

    [Fact]
    public async Task Deactivated_employee_is_rejected_before_task_lookup()
    {
        var (service, repository, authorization) = CreateService();
        authorization.Add(EmployeeAId, isActive: false);

        await Assert.ThrowsAsync<TaskAccessDeniedException>(() => service.ListAsync(EmployeeAId, false, CancellationToken.None));
        Assert.False(repository.FindCalled);
    }

    [Fact]
    public async Task Timeline_is_system_calculated_from_deadline_and_completion_time()
    {
        var (service, _, _) = CreateService(now: Now.AddDays(1));
        var task = await CreateAsync(service, ChiefExecutiveOfficerId, [EmployeeAId], Now.AddHours(-1));

        Assert.Equal(TaskTimelineStatus.Overdue, task.TimelineStatus);
    }

    [Fact]
    public async Task Archived_tasks_are_hidden_from_normal_lists_and_archive_filter_fails_closed()
    {
        var (service, _, _) = CreateService();
        var task = await CreateAsync(service, ChiefExecutiveOfficerId, EmployeeAId);

        var archived = await service.ArchiveAsync(
            new ArchiveTaskCommand(ChiefExecutiveOfficerId, task.Id, task.RowVersion, Guid.NewGuid()),
            CancellationToken.None);

        Assert.Empty(await service.ListAsync(EmployeeAId, includeArchived: false, cancellationToken: CancellationToken.None));
        await Assert.ThrowsAsync<TaskAccessDeniedException>(() => service.GetAsync(
            EmployeeAId,
            archived.Id,
            includeArchived: true,
            cancellationToken: CancellationToken.None));
    }

    private static async Task<TaskSnapshot> CreateAsync(
        ITaskService service,
        Guid creatorId,
        params Guid[] assignees)
    {
        return await CreateAsync(service, creatorId, assignees, Now.AddHours(1));
    }

    private static async Task<TaskSnapshot> CreateAsync(
        ITaskService service,
        Guid creatorId,
        Guid[] assignees,
        DateTimeOffset deadline)
    {
        return await service.CreateAsync(
            new CreateTaskCommand(
                creatorId,
                "Prepare report",
                "Prepare the monthly internal report.",
                TaskPriority.Normal,
                deadline,
                "Asia/Amman",
                assignees,
                Guid.NewGuid()),
            CancellationToken.None);
    }

    private static (TaskManagementService Service, TestTaskRepository Repository, TestTaskAuthorization Authorization) CreateService(
        DateTimeOffset? now = null)
    {
        var authorization = new TestTaskAuthorization();
        authorization.Add(ChiefExecutiveOfficerId, isCeo: true);
        authorization.Add(AdministratorId, isGlobalAdministrator: true);
        authorization.Add(HeadId, headDepartmentIds: [DepartmentAId]);
        authorization.Add(EmployeeAId);
        authorization.Add(EmployeeBId);

        var repository = new TestTaskRepository();
        repository.SetActiveDepartment(ChiefExecutiveOfficerId, null);
        repository.SetActiveDepartment(AdministratorId, null);
        repository.SetActiveDepartment(HeadId, DepartmentAId);
        repository.SetActiveDepartment(EmployeeAId, DepartmentAId);
        repository.SetActiveDepartment(EmployeeBId, DepartmentBId);
        return (
            new TaskManagementService(
                repository,
                authorization,
                new TestTaskArchivedAccessPolicy(false),
                new TaskValidator(new TaskPolicy()),
                new TestTimeProvider(now ?? Now)),
            repository,
            authorization);
    }
}
