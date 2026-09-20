using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Chat.Api;

[Authorize(Policy = ChatAuthorization.Use)]
public sealed class ChatHub(
    IChatActorResolver actorResolver,
    ILogger<ChatHub> logger) : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (Context.User?.Identity?.IsAuthenticated is not true)
        {
            Context.Abort();
            return;
        }

        var actor = await actorResolver.ResolveAsync(Context.User, Context.ConnectionAborted);
        if (actor is null)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            ChatRequestIdentity.UserGroup(actor.EmployeeId),
            Context.ConnectionAborted);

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

            _ = AbortWhenExpiredAsync(delay, Context, logger);
        }
    }

    internal static async Task AbortWhenExpiredAsync(
        TimeSpan delay,
        HubCallerContext context,
        ILogger logger)
    {
        try
        {
            await Task.Delay(delay, context.ConnectionAborted);
            context.Abort();
        }
        catch (OperationCanceledException) when (context.ConnectionAborted.IsCancellationRequested)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Chat connection expiration task failed with {FailureType}.",
                exception.GetType().Name);
        }
    }
}
