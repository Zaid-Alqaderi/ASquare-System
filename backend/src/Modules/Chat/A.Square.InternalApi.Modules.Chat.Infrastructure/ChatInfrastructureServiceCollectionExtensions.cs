using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

public static class ChatInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInternalChatInfrastructure(
        this IServiceCollection services,
        IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IInternalModelContributor, ChatEntityModelContributor>();
        services.AddSingleton<IInternalModelContributor, StaffDirectoryModelContributor>();
        services.AddOptions<ChatAttachmentOptions>();
        services.AddOptions<ChatStaffDirectoryOptions>();
        if (configuration is not null)
        {
            services.Configure<ChatAttachmentOptions>(configuration.GetSection("Chat:Attachments"));
            services.Configure<ChatStaffDirectoryOptions>(configuration.GetSection(ChatStaffDirectoryOptions.SectionName));
        }
        services.TryAddScoped<IStaffDirectoryStore, EfStaffDirectory>();
        services.TryAddScoped<IStaffDirectory>(sp => sp.GetRequiredService<IStaffDirectoryStore>());
        services.TryAddScoped<IStaffDirectoryQuery, EfStaffDirectoryQuery>();
        services.TryAddScoped<IStaffDirectorySynchronizer, StaffDirectorySynchronizer>();
        services.TryAddSingleton<IStaffDirectorySource, UnavailableStaffDirectorySource>();
        services.AddHostedService<StaffDirectorySynchronizationHostedService>();
        services.TryAddScoped<IChatParticipantDirectory, StaffDirectoryChatParticipantDirectory>();
        var attachmentOptions = configuration?.GetSection("Chat:Attachments").Get<ChatAttachmentOptions>();
        if (attachmentOptions is { IsUsable: true })
        {
            services.AddScoped<FileSystemChatAttachmentStorage>();
            services.AddScoped<IChatAttachmentReferenceResolver>(sp => sp.GetRequiredService<FileSystemChatAttachmentStorage>());
            services.AddScoped<IChatAttachmentService>(sp => sp.GetRequiredService<FileSystemChatAttachmentStorage>());
            services.AddScoped<IChatAttachmentScanResultSink>(sp => sp.GetRequiredService<FileSystemChatAttachmentStorage>());
            services.AddScoped<IChatAttachmentReconciler, FileSystemChatAttachmentReconciler>();
        }
        else
        {
            services.TryAddSingleton<IChatAttachmentReferenceResolver, UnavailableChatAttachmentReferenceResolver>();
            services.TryAddSingleton<IChatAttachmentService, UnavailableChatAttachmentService>();
            services.TryAddSingleton<IChatAttachmentScanResultSink, UnavailableChatAttachmentScanResultSink>();
            services.AddSingleton<IChatAttachmentReconciler, UnavailableChatAttachmentReconciler>();
        }
        services.AddHostedService<ChatAttachmentReconciliationHostedService>();
        services.TryAddSingleton<IChatEventPublisher, NoopChatEventPublisher>();
        services.AddScoped<IChatRealtimeMembership, EfChatRealtimeMembership>();
        services.AddScoped<IChatRealtimeAudience, EfChatRealtimeAudience>();
        services.AddScoped<IChatRepository, EfChatRepository>();
        return services;
    }
}
