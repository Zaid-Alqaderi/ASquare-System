using System.Security.Claims;
using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.SignalR;

namespace A.Square.InternalSystem.Chat.Api;

internal sealed class ChatUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var employeeId = connection.User?.FindFirstValue("employee_id");
        return Guid.TryParse(employeeId, out var id) && id != Guid.Empty
            ? ChatUserIdentity.FromEmployeeId(id)
            : null;
    }
}
