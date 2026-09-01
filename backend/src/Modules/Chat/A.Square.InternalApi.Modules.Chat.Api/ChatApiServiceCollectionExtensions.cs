using Microsoft.Extensions.DependencyInjection;
using A.Square.InternalApi.Modules.Chat.Application;

namespace A.Square.InternalApi.Modules.Chat.Api;

public static class ChatApiServiceCollectionExtensions
{
    public static IMvcBuilder AddInternalChatApi(this IMvcBuilder mvc)
    {
        mvc.Services.AddSingleton<IChatEventPublisher, SignalRChatEventPublisher>();
        return mvc;
    }
}
