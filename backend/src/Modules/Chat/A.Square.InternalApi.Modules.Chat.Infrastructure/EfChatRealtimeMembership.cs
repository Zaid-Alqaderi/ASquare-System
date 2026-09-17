using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

internal sealed class EfChatRealtimeMembership(InternalSystemDbContext db) : IChatRealtimeMembership
{
    public Task<bool> IsActiveMemberAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken = default) =>
        db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .AnyAsync(member =>
                member.ConversationId == conversationId
                && member.TenantId == actor.TenantId
                && member.ObjectId == actor.ObjectId
                && member.IsActive
                && member.Conversation.IsActive,
                cancellationToken);
}
