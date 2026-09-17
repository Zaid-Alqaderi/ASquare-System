using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Modules.Chat.Domain;
using A.Square.InternalApi.Modules.Chat.Infrastructure;
using A.Square.InternalApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace A.Square.InternalApi.ChatIntegrationTests;

public sealed class ChatPostgreSqlFixture : IAsyncLifetime
{
    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder()
        .WithImage("postgres:18")
        .WithDatabase("asquare_chat_test")
        .WithUsername("asquare")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    public Task InitializeAsync() => Container.StartAsync();

    public async Task DisposeAsync() => await Container.DisposeAsync();

    public async Task<ServiceProvider> CreateScopeAsync()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddDbContext<InternalSystemDbContext>(options => options.UseNpgsql(
            Container.GetConnectionString(),
            npgsql => npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName)));
        services.AddInternalChatInfrastructure();
        services.RemoveAll<IChatParticipantDirectory>();
        services.AddSingleton<IChatParticipantDirectory, TestParticipantDirectory>();
        services.RemoveAll<IChatAttachmentReferenceResolver>();
        services.AddSingleton<IChatAttachmentReferenceResolver, UnavailableChatAttachmentReferenceResolver>();

        var provider = services.BuildServiceProvider(validateScopes: true);
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            await db.Database.MigrateAsync();
            await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM chat_attachments; DELETE FROM chat_message_events; DELETE FROM chat_messages; DELETE FROM chat_conversation_members; DELETE FROM chat_conversations; DELETE FROM staff_directory_entries;");
        }

        return provider;
    }
}

[CollectionDefinition(Name)]
public sealed class ChatPostgreSqlCollection : ICollectionFixture<ChatPostgreSqlFixture>
{
    public const string Name = "chat-postgresql";
}

internal sealed class TestParticipantDirectory : IChatParticipantDirectory
{
    private static readonly IReadOnlyDictionary<ChatParticipant, string> Names = new Dictionary<ChatParticipant, string>
    {
        [new ChatParticipant(ChatIntegrationTests.TenantA, ChatIntegrationTests.ObjectA)] = "Alice",
        [new ChatParticipant(ChatIntegrationTests.TenantB, ChatIntegrationTests.ObjectB)] = "Bob",
        [new ChatParticipant(ChatIntegrationTests.TenantC, ChatIntegrationTests.ObjectC)] = "Carol",
    };

    public ValueTask<ChatParticipantSnapshot?> FindActiveAsync(
        ChatParticipant participant,
        CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(
            Names.TryGetValue(participant, out var name)
                ? new ChatParticipantSnapshot(participant, name)
                : null);
}
