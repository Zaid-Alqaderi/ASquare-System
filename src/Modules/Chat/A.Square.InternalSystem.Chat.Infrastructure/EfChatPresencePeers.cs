using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal sealed class EfChatPresencePeers(IInternalSystemDbSession db) : IChatPresencePeers
{
    public async Task<IReadOnlyList<Guid>> ListPeerEmployeeIdsAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        if (employeeId == Guid.Empty)
        {
            return [];
        }

        var members = db.Set<ChatConversationMemberEntity>().AsNoTracking();
        var mine = members
            .Where(member => member.EmployeeId == employeeId && member.LeftAt == null)
            .Select(member => member.ConversationId);

        return await members
            .Where(member => member.LeftAt == null
                && member.EmployeeId != employeeId
                && mine.Contains(member.ConversationId))
            .Select(member => member.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }
}
