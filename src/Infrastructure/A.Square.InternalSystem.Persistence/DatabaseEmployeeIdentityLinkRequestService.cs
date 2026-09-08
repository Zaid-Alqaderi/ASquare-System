using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseEmployeeIdentityLinkRequestService(InternalSystemDbContext database)
    : IEmployeeIdentityLinkRequestService
{
    public async Task<Guid> RequestLinkAsync(
        LinkEmployeeIdentityRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SubjectId);

        var link = new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = request.EmployeeId,
            IdentityProvider = request.Provider,
            TenantId = request.TenantId,
            SubjectId = request.SubjectId,
            LinkedAt = request.LinkedAt,
            LinkedByEmployeeId = request.LinkedByEmployeeId,
        };

        database.EmployeeIdentityLinks.Add(link);
        await database.SaveChangesAsync(cancellationToken);
        return link.Id;
    }

    public async Task<bool> RequestUnlinkAsync(
        UnlinkEmployeeIdentityRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SubjectId);

        var link = await database.EmployeeIdentityLinks.SingleOrDefaultAsync(
            candidate =>
                candidate.UnlinkedAt == null &&
                candidate.IdentityProvider == request.Provider &&
                candidate.TenantId == request.TenantId &&
                candidate.SubjectId == request.SubjectId,
            cancellationToken);

        if (link is null)
        {
            return false;
        }

        if (request.UnlinkedAt < link.LinkedAt)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "UnlinkedAt cannot precede LinkedAt.");
        }

        link.UnlinkedAt = request.UnlinkedAt;
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }
}
