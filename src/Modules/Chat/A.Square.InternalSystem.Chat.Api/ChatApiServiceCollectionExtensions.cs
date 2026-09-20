using Microsoft.Extensions.DependencyInjection;
using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.SignalR;

namespace A.Square.InternalSystem.Chat.Api;

public static class ChatApiServiceCollectionExtensions
{
    public static IMvcBuilder AddInternalChatApi(this IMvcBuilder mvc)
    {
        mvc.Services.AddSignalR();
        mvc.Services.AddSingleton<IUserIdProvider, ChatUserIdProvider>();
        mvc.Services.AddScoped<IChatEventPublisher, SignalRChatEventPublisher>();
        return mvc;
    }
}
