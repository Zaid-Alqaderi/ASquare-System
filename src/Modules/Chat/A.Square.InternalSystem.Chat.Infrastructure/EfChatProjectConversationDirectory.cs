using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal sealed class EfChatProjectConversationDirectory(IInternalSystemDbSession db) : IChatProjectConversationDirectory
{
    public async Task<Guid?> GetGroupConversationIdAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var conversation = await db.Set<ChatConversationEntity>()
            .AsNoTracking()
            .Where(entity => entity.ProjectId == projectId && entity.ConversationType == ChatConversationType.Group)
            .Select(entity => new { entity.Id })
            .SingleOrDefaultAsync(cancellationToken);
        return conversation?.Id;
    }
}
