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
        if (configuration is not null)
        {
            services.Configure<ChatAttachmentOptions>(configuration.GetSection("Chat:Attachments"));
            services.Configure<ChatNotificationOptions>(configuration.GetSection("Chat:Notifications"));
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
            RegisterAttachmentScanner(services, attachmentOptions.Scanner, environment);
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
        // Fall back to noop when the main Persistence project has not registered the real writer
        // (e.g. integration tests that inject IInternalSystemDbSession directly).
        services.TryAddSingleton<INotificationOutboxWriter, NoopNotificationOutboxWriter>();
        if (chatPersistenceEnabled)
        {
            services.AddScoped<IChatRealtimeMembership, EfChatRealtimeMembership>();
            services.AddScoped<IChatRealtimeAudience, EfChatRealtimeAudience>();
            services.AddScoped<IChatRepository, EfChatRepository>();
        }
        else
        {
            services.TryAddSingleton<IChatRealtimeMembership, UnavailableChatRealtimeMembership>();
            services.TryAddSingleton<IChatRealtimeAudience, UnavailableChatRealtimeAudience>();
            services.TryAddSingleton<IChatRepository, UnavailableChatRepository>();
        }
        return services;
    }

    /// <summary>
    /// Selects the inline attachment scanner and fails startup when none can be configured safely.
    /// A scanner registered directly in DI (tests, custom hosts) wins. Otherwise the configured provider
    /// is used; the Development provider, or no provider at all, is allowed only in Development/Testing.
    /// </summary>
    private static void RegisterAttachmentScanner(
        IServiceCollection services,
        ChatAttachmentScannerOptions scanner,
        IHostEnvironment? environment)
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IChatAttachmentScanner)))
        {
            return;
        }

        var relaxed = environment?.IsDevelopment() == true || environment?.IsEnvironment("Testing") == true;
        var provider = scanner.Provider?.Trim();
        if (string.Equals(provider, ChatAttachmentScannerOptions.ClamAvProvider, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(scanner.Host) || scanner.Port is < 1 or > 65535 || scanner.TimeoutSeconds < 1)
            {
                throw new InvalidOperationException(
                    "Chat:Attachments:Scanner requires Host, a Port from 1 to 65535 and TimeoutSeconds of at least 1 when Provider is ClamAv.");
            }

            services.AddSingleton<IChatAttachmentScanner, ClamAvChatAttachmentScanner>();
            return;
        }

        if (relaxed && (string.IsNullOrWhiteSpace(provider)
            || string.Equals(provider, ChatAttachmentScannerOptions.DevelopmentProvider, StringComparison.OrdinalIgnoreCase)))
        {
            services.AddSingleton<IChatAttachmentScanner, DevelopmentChatAttachmentScanner>();
            return;
        }

        throw new InvalidOperationException(
            "Chat attachments require a virus scanner outside Development/Testing. "
            + "Set Chat:Attachments:Scanner:Provider=ClamAv with Host, Port and TimeoutSeconds "
            + "(the Development provider is not allowed here), or set Chat:Attachments:MaxBytes=0 to disable attachments.");
    }
}
