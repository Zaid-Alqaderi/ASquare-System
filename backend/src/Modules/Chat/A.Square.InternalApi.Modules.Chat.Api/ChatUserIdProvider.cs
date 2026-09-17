using System.Security.Claims;
using A.Square.InternalApi.Modules.Chat.Application;
using Microsoft.AspNetCore.SignalR;

namespace A.Square.InternalApi.Modules.Chat.Api;

internal sealed class ChatUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var tenant = connection.User?.FindFirstValue("tid");
        var objectId = connection.User?.FindFirstValue("oid");
        return Guid.TryParse(tenant, out var tenantId)
            && Guid.TryParse(objectId, out var actorId)
            && tenantId != Guid.Empty
            && actorId != Guid.Empty
            ? ChatUserIdentity.FromIds(tenantId, actorId)
            : null;
    }
}
