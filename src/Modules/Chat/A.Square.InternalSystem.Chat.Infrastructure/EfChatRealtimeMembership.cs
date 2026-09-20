using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal sealed class EfChatRealtimeMembership(IInternalSystemDbSession db) : IChatRealtimeMembership
{
    public Task<bool> IsActiveMemberAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken = default) =>
        db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .AnyAsync(member =>
                member.ConversationId == conversationId
                && member.EmployeeId == actor.EmployeeId
                && member.LeftAt == null
                && member.Conversation.ArchivedAt == null,
                cancellationToken);
}
