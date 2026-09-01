using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Chat.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace A.Square.InternalApi.Modules.Chat.Api;

[Authorize(Policy = InternalCapabilities.ChatUse)]
public sealed class ChatHub(
    ICurrentActorAccessor actorAccessor,
    IChatRealtimeMembership membership) : Hub
{
    public async Task JoinConversation(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var actor = await actorAccessor.GetCurrentAsync(cancellationToken);
        if (actor is null)
        {
            Context.Abort();
            return;
        }

        var chatActor = new ChatActor(
            actor.TenantId,
            actor.ObjectId,
            actor.DisplayNameSnapshot ?? "Internal user");
        if (!await membership.IsActiveMemberAsync(chatActor, conversationId, cancellationToken))
        {
            throw new HubException("Conversation membership is not available.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(conversationId), cancellationToken);
    }

    public Task LeaveConversation(Guid conversationId, CancellationToken cancellationToken = default) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(conversationId), cancellationToken);

    private static string GroupName(Guid conversationId) => $"chat:{conversationId:D}";

    internal static string Group(Guid conversationId) => GroupName(conversationId);
}
