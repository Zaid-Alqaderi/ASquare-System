using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Chat.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace A.Square.InternalApi.Modules.Chat.Api;

[Authorize(Policy = InternalCapabilities.ChatUse)]
public sealed class ChatHub(
    IChatActorResolver actorResolver,
    IChatRealtimeMembership membership) : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (Context.User?.Identity?.IsAuthenticated is not true
            || await actorResolver.ResolveAsync(Context.User, Context.ConnectionAborted) is null)
        {
            Context.Abort();
            return;
        }

        await base.OnConnectedAsync();

        var expiration = Context.User?.FindFirst("exp")?.Value;
        if (long.TryParse(expiration, out var unixSeconds))
        {
            var expiresAt = DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
            var delay = expiresAt - DateTimeOffset.UtcNow;
            if (delay <= TimeSpan.Zero)
            {
                Context.Abort();
                return;
            }

            _ = AbortWhenExpiredAsync(delay);
        }
    }

    private async Task AbortWhenExpiredAsync(TimeSpan delay)
    {
        try
        {
            await Task.Delay(delay);
            Context.Abort();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public async Task JoinConversation(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var actor = await actorResolver.ResolveAsync(Context.User!, cancellationToken);
        if (actor is null)
        {
            Context.Abort();
            return;
        }

        var chatActor = new ChatActor(
            actor.TenantId,
            actor.ObjectId,
            actor.DisplayName);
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
