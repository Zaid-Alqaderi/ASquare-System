using Microsoft.Extensions.DependencyInjection;
using A.Square.InternalApi.Modules.Chat.Application;
using Microsoft.AspNetCore.SignalR;

namespace A.Square.InternalApi.Modules.Chat.Api;

public static class ChatApiServiceCollectionExtensions
{
    public static IMvcBuilder AddInternalChatApi(this IMvcBuilder mvc)
    {
        mvc.Services.AddSingleton<IUserIdProvider, ChatUserIdProvider>();
        mvc.Services.AddScoped<IChatEventPublisher, SignalRChatEventPublisher>();
        return mvc;
    }
}
