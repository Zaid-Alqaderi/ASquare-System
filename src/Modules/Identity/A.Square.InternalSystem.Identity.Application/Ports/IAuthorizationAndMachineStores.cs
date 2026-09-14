using A.Square.InternalSystem.Identity.Domain.Authorization;
using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IAuthorizationStore
{
    Task<Role?> GetRoleByIdAsync(Guid roleId, CancellationToken cancellationToken);
    Task<EmployeeRole?> GetActiveAssignmentAsync(Guid employeeId, Guid roleId, CancellationToken cancellationToken);
    Task AddAssignmentAsync(EmployeeRole assignment, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> ListPermissionNamesAsync(Guid employeeId, CancellationToken cancellationToken);
}

public interface IMachineClientStore
{
    Task<MachineClient?> GetByClientIdAsync(string clientId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MachineClientCredential>> ListActiveCredentialsAsync(Guid machineClientId, CancellationToken cancellationToken);
    Task AddCredentialAsync(MachineClientCredential credential, CancellationToken cancellationToken);
    Task<MachineClientCredential?> GetCredentialByIdAsync(Guid credentialId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> ListScopesAsync(Guid machineClientId, CancellationToken cancellationToken);
}
