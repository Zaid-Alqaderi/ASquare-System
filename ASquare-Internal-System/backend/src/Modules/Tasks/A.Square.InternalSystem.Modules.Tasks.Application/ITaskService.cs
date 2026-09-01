using A.Square.InternalSystem.Modules.Tasks.Domain;

namespace A.Square.InternalSystem.Modules.Tasks.Application;

public interface ITaskService
{
    Task<IReadOnlyList<TaskSnapshot>> ListAsync(
        Guid actorEmployeeId,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<TaskSnapshot> GetAsync(
        Guid actorEmployeeId,
        Guid taskId,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<TaskSnapshot> CreateAsync(CreateTaskCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> UpdateAsync(UpdateTaskCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> CancelAsync(CancelTaskCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> ArchiveAsync(ArchiveTaskCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> RestoreAsync(RestoreTaskCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> AcceptAsync(AcceptTaskAssignmentCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> RejectAsync(RejectTaskAssignmentCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> StartAsync(StartTaskAssignmentCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> CompleteAsync(CompleteTaskAssignmentCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> ReplaceAsync(ReplaceTaskAssignmentCommand command, CancellationToken cancellationToken);

    Task<TaskSnapshot> WithdrawAsync(WithdrawTaskAssignmentCommand command, CancellationToken cancellationToken);
}
