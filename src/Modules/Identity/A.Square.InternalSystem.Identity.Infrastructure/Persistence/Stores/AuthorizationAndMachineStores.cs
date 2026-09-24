using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Authorization;
using A.Square.InternalSystem.Identity.Domain.MachineClients;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Stores;

internal sealed class AuthorizationStore(IInternalSystemDbSession dbContext) : IAuthorizationStore
{
    public Task<Role?> GetRoleByIdAsync(Guid roleId, CancellationToken cancellationToken) =>
        dbContext.Set<Role>().SingleOrDefaultAsync(role => role.Id == roleId, cancellationToken);

    public Task<EmployeeRole?> GetActiveAssignmentAsync(
        Guid employeeId,
        Guid roleId,
        CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeRole>().SingleOrDefaultAsync(
            assignment => assignment.EmployeeId == employeeId
                && assignment.RoleId == roleId
                && assignment.RevokedAt == null,
            cancellationToken);

    public Task AddAssignmentAsync(EmployeeRole assignment, CancellationToken cancellationToken)
    {
        dbContext.Set<EmployeeRole>().Add(assignment);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<string>> ListPermissionNamesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var roleIds = dbContext.Set<EmployeeRole>()
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.RevokedAt == null)
            .Select(assignment => assignment.RoleId);

        return await dbContext.Set<RolePermission>()
            .Where(grant => roleIds.Contains(grant.RoleId))
            .Join(
                dbContext.Set<Permission>(),
                grant => grant.PermissionId,
                permission => permission.Id,
                (_, permission) => permission.Name)
            .Distinct()
            .OrderBy(name => name)
            .ToListAsync(cancellationToken);
    }
}

internal sealed class MachineClientStore(IInternalSystemDbSession dbContext) : IMachineClientStore
{
    public Task<MachineClient?> GetByClientIdAsync(string clientId, CancellationToken cancellationToken) =>
        dbContext.Set<MachineClient>().SingleOrDefaultAsync(client => client.ClientId == clientId, cancellationToken);

    public async Task<IReadOnlyList<MachineClientCredential>> ListActiveCredentialsAsync(
        Guid machineClientId,
        CancellationToken cancellationToken) =>
        await dbContext.Set<MachineClientCredential>()
            .Where(credential => credential.MachineClientId == machineClientId && credential.RevokedAt == null)
            .ToListAsync(cancellationToken);

    public Task AddCredentialAsync(MachineClientCredential credential, CancellationToken cancellationToken)
    {
        dbContext.Set<MachineClientCredential>().Add(credential);
        return Task.CompletedTask;
    }

    public Task<MachineClientCredential?> GetCredentialByIdAsync(Guid credentialId, CancellationToken cancellationToken) =>
        dbContext.Set<MachineClientCredential>().SingleOrDefaultAsync(
            credential => credential.Id == credentialId,
            cancellationToken);

    public async Task<IReadOnlyList<string>> ListScopesAsync(Guid machineClientId, CancellationToken cancellationToken) =>
        await dbContext.Set<MachineClientScope>()
            .Where(scope => scope.MachineClientId == machineClientId)
            .Select(scope => scope.Scope)
            .Distinct()
            .OrderBy(scope => scope)
            .ToListAsync(cancellationToken);
}
