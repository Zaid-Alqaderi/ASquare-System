using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Chat.Api;

public static class ChatApiServiceCollectionExtensions
{
    public static IMvcBuilder AddInternalChatApi(this IMvcBuilder mvc)
    {
        mvc.Services.AddSignalR();
        mvc.Services.AddSingleton<IUserIdProvider, ChatUserIdProvider>();
        mvc.Services.AddScoped<IChatEventPublisher, SignalRChatEventPublisher>();
        mvc.Services.AddSingleton<ChatPresenceTracker>();
        mvc.Services.AddScoped<ChatPresenceService>();
        return mvc;
    }
}
