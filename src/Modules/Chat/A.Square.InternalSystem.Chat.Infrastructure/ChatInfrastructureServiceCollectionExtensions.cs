using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Chat.Infrastructure;

public static class ChatInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInternalChatInfrastructure(
        this IServiceCollection services,
        IConfiguration? configuration = null,
        IHostEnvironment? environment = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var chatPersistenceEnabled = configuration is not null
            && bool.TryParse(configuration["Chat:Persistence:Enabled"], out var enabled)
            && enabled;
        services.AddOptions<ChatAttachmentOptions>();
        services.AddOptions<ChatNotificationOptions>();
        services.AddOptions<ChatAvatarProcessingOptions>();
        if (configuration is not null)
        {
            services.Configure<ChatAttachmentOptions>(configuration.GetSection("Chat:Attachments"));
            services.Configure<ChatNotificationOptions>(configuration.GetSection("Chat:Notifications"));
            services.Configure<ChatAvatarProcessingOptions>(configuration.GetSection("Chat:AvatarProcessing"));
        }
        if (chatPersistenceEnabled)
        {
            services.TryAddScoped<IStaffDirectory, EmployeeStaffDirectory>();
            services.TryAddScoped<IStaffDirectoryQuery, EmployeeStaffDirectoryQuery>();
            services.TryAddScoped<IChatParticipantDirectory, StaffDirectoryChatParticipantDirectory>();
        }
        else
        {
            // Do not expose partial Chat behavior while its tables are absent from
            // the single approved InternalSystemDbContext model.
            services.TryAddSingleton<IStaffDirectoryQuery, UnavailableStaffDirectoryQuery>();
            services.TryAddSingleton<IChatParticipantDirectory, UnavailableChatParticipantDirectory>();
        }
        var attachmentOptions = configuration?.GetSection("Chat:Attachments").Get<ChatAttachmentOptions>();
        if (chatPersistenceEnabled && attachmentOptions is { IsUsable: true })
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
        var avatarProcessingOptions = configuration?.GetSection("Chat:AvatarProcessing").Get<ChatAvatarProcessingOptions>();
        if (avatarProcessingOptions is null || avatarProcessingOptions.IsUsable)
        {
            services.TryAddSingleton<IChatAvatarImageProcessor, ImageSharpChatAvatarImageProcessor>();
        }
        else
        {
            services.TryAddSingleton<IChatAvatarImageProcessor, UnavailableChatAvatarImageProcessor>();
        }
        services.TryAddSingleton<IChatEventPublisher, NoopChatEventPublisher>();
        // Fall back to noop when the main Persistence project has not registered the real writer
        // (e.g. integration tests that inject IInternalSystemDbSession directly).
        services.TryAddSingleton<INotificationOutboxWriter, NoopNotificationOutboxWriter>();
        if (chatPersistenceEnabled)
        {
            services.AddScoped<IChatRealtimeMembership, EfChatRealtimeMembership>();
            services.AddScoped<IChatRealtimeAudience, EfChatRealtimeAudience>();
            services.AddScoped<IChatPresencePeers, EfChatPresencePeers>();
            services.AddScoped<IChatRepository, EfChatRepository>();
            services.AddScoped<IChatReactionService, EfChatReactionService>();
            services.AddScoped<IChatProjectConversationDirectory, EfChatProjectConversationDirectory>();
        }
        else
        {
            services.TryAddSingleton<IChatRealtimeMembership, UnavailableChatRealtimeMembership>();
            services.TryAddSingleton<IChatRealtimeAudience, UnavailableChatRealtimeAudience>();
            services.TryAddSingleton<IChatPresencePeers, UnavailableChatPresencePeers>();
            services.TryAddSingleton<IChatRepository, UnavailableChatRepository>();
            services.TryAddSingleton<IChatReactionService, UnavailableChatReactionService>();
            services.TryAddSingleton<IChatProjectConversationDirectory, UnavailableChatProjectConversationDirectory>();
        }
        return services;
    }
}
