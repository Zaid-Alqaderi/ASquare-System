namespace A.Square.InternalSystem.Modules.Employment.Application;

public interface IEmploymentService
{
    Task<IReadOnlyList<EmploymentEmployeeSnapshot>> ListAsync(Guid actorEmployeeId, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> GetAsync(Guid actorEmployeeId, Guid targetEmployeeId, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> CreateAsync(CreateEmployeeCommand command, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> ActivateAsync(EmployeeMutationCommand command, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> DeactivateAsync(EmployeeMutationCommand command, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> ReactivateAsync(EmployeeMutationCommand command, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> PromoteAsync(PromoteEmployeeCommand command, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> TransferAsync(TransferEmployeeCommand command, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> RevokeDepartmentAsync(EmployeeMutationCommand command, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> AssignRoleAsync(AssignRoleCommand command, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> RevokeRoleAsync(RevokeRoleCommand command, CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> AssignCommitteeMembershipAsync(
        AssignCommitteeMembershipCommand command,
        CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> RevokeCommitteeMembershipAsync(
        RevokeCommitteeMembershipCommand command,
        CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot> HandoverCeoAsync(
        HandoverCeoCommand command,
        CancellationToken cancellationToken);
}
