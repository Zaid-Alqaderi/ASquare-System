using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.MachineClients;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Stores;

internal sealed class MachineClientStore(IInternalSystemDbSession dbContext) : IMachineClientStore
{
    public Task<MachineClient?> GetByClientIdAsync(string clientId, CancellationToken cancellationToken) =>
        dbContext.Set<MachineClient>().SingleOrDefaultAsync(client => client.ClientId == clientId, cancellationToken);

    public Task<MachineClient?> GetByIdAsync(Guid machineClientId, CancellationToken cancellationToken) =>
        dbContext.Set<MachineClient>().SingleOrDefaultAsync(client => client.Id == machineClientId, cancellationToken);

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

    public Task AddAsync(MachineClient client, CancellationToken cancellationToken)
    {
        dbContext.Set<MachineClient>().Add(client);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<MachineClient>> ListAsync(
        MachineClientCategory category,
        string? search,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Set<MachineClient>().Where(client => client.Category == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var needle = search.Trim().ToLower();
            query = query.Where(client =>
                client.Name.ToLower().Contains(needle)
                || (client.Consumer != null && client.Consumer.ToLower().Contains(needle))
                || client.ClientId.ToLower().Contains(needle));
        }

        return await query.OrderByDescending(client => client.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MachineClientCredential>> ListAllCredentialsAsync(
        Guid machineClientId,
        CancellationToken cancellationToken) =>
        await dbContext.Set<MachineClientCredential>()
            .Where(credential => credential.MachineClientId == machineClientId)
            .OrderByDescending(credential => credential.VersionNumber)
            .ToListAsync(cancellationToken);

    public async Task<int> NextCredentialVersionAsync(Guid machineClientId, CancellationToken cancellationToken)
    {
        var max = await dbContext.Set<MachineClientCredential>()
            .Where(credential => credential.MachineClientId == machineClientId)
            .Select(credential => (int?)credential.VersionNumber)
            .MaxAsync(cancellationToken);
        return (max ?? 0) + 1;
    }
}
