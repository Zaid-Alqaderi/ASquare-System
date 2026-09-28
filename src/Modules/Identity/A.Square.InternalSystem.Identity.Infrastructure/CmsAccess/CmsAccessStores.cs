using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.CmsAccess;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.CmsAccess;

internal sealed class CmsOpeningTokenStore(IInternalSystemDbSession dbContext) : ICmsOpeningTokenStore
{
    public Task AddAsync(CmsOpeningToken token, CancellationToken cancellationToken)
    {
        dbContext.Set<CmsOpeningToken>().Add(token);
        return Task.CompletedTask;
    }

    public async Task<CmsTokenRedeemResult> TryRedeemAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // One statement decides the race: only a row that is still unused and unexpired can be flipped, and only one
        // concurrent caller can flip it. A row count of exactly one is the sole path to success.
        var rows = await dbContext.Set<CmsOpeningToken>()
            .Where(token => token.TokenHash == tokenHash && token.UsedAt == null && token.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.UsedAt, (DateTimeOffset?)now),
                cancellationToken);
        if (rows == 1)
        {
            var employeeId = await dbContext.Set<CmsOpeningToken>()
                .AsNoTracking()
                .Where(token => token.TokenHash == tokenHash)
                .Select(token => token.EmployeeId)
                .SingleAsync(cancellationToken);
            return new CmsTokenRedeemResult(employeeId, null);
        }

        // Failed. Work out why, for the internal log only.
        var row = await dbContext.Set<CmsOpeningToken>()
            .AsNoTracking()
            .Where(token => token.TokenHash == tokenHash)
            .Select(token => new { token.UsedAt, token.ExpiresAt })
            .SingleOrDefaultAsync(cancellationToken);
        var reason = row is null
            ? CmsTokenRedeemFailure.NotFound
            : row.UsedAt is not null
                ? CmsTokenRedeemFailure.AlreadyUsed
                : CmsTokenRedeemFailure.Expired;
        return new CmsTokenRedeemResult(null, reason);
    }
}

internal sealed class CmsAccessAuditStore(IInternalSystemDbSession dbContext) : ICmsAccessAuditStore
{
    public Task AddAsync(CmsAccessAuditEntry entry, CancellationToken cancellationToken)
    {
        dbContext.Set<CmsAccessAuditEntry>().Add(entry);
        return Task.CompletedTask;
    }
}
