using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal sealed class EfChatRealtimeAudience(IInternalSystemDbSession db) : IChatRealtimeAudience
{
    public async Task<IReadOnlyList<string>> ListActiveUserIdsAsync(
        Guid conversationId,
        long? messageSequence = null,
        Guid? alsoIncludeEmployeeId = null,
        CancellationToken cancellationToken = default)
    {
        if (conversationId == Guid.Empty || messageSequence is < 0)
        {
            return [];
        }

        var members = await db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .Where(member => member.ConversationId == conversationId
                && member.LeftAt == null
                && (messageSequence == null || member.VisibleFromSequence <= messageSequence)
                && member.Conversation.ArchivedAt == null)
            .Select(member => member.EmployeeId)
            .ToListAsync(cancellationToken);

        if (alsoIncludeEmployeeId is { } included
            && included != Guid.Empty
            && !members.Contains(included))
        {
            members.Add(included);
        }

        return members
            .Select(ChatUserIdentity.FromEmployeeId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}
