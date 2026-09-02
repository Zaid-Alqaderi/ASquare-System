using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

internal sealed class EfChatRealtimeAudience(InternalSystemDbContext db) : IChatRealtimeAudience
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
                && member.IsActive
                && member.Conversation.IsActive)
            .Select(member => new { member.TenantId, member.ObjectId })
            .ToListAsync(cancellationToken);

        return members
            .Select(member => ChatUserIdentity.FromIds(member.TenantId, member.ObjectId))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}
