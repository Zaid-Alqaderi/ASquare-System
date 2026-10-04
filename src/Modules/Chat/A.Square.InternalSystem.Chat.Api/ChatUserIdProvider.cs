using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace A.Square.InternalSystem.Chat.Api;

internal sealed class ChatUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) =>
        ChatRequestIdentity.TryGetEmployeeIdValue(connection.User);
}
