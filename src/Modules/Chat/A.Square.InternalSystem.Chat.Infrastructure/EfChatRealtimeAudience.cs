using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal sealed class EfChatRealtimeAudience(IInternalSystemDbSession db) : IChatRealtimeAudience
{
    public async Task<IReadOnlyList<string>> ListActiveUserIdsAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        if (conversationId == Guid.Empty)
        {
            return [];
        }

        var members = await db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .Where(member => member.ConversationId == conversationId
                && member.LeftAt == null
                && member.Conversation.ArchivedAt == null)
            .Select(member => member.EmployeeId)
            .ToListAsync(cancellationToken);

        return members
            .Select(ChatUserIdentity.FromEmployeeId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}
