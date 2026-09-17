using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Modules.Chat.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalApi.ChatIntegrationTests;

[Collection(ChatPostgreSqlCollection.Name)]
public sealed class ChatIntegrationTests(ChatPostgreSqlFixture fixture)
{
    internal static readonly Guid TenantA = Guid.Parse("81000000-0000-0000-0000-000000000001");
    internal static readonly Guid ObjectA = Guid.Parse("82000000-0000-0000-0000-000000000001");
    internal static readonly Guid TenantB = Guid.Parse("81000000-0000-0000-0000-000000000002");
    internal static readonly Guid ObjectB = Guid.Parse("82000000-0000-0000-0000-000000000002");
    internal static readonly Guid TenantC = Guid.Parse("81000000-0000-0000-0000-000000000003");
    internal static readonly Guid ObjectC = Guid.Parse("82000000-0000-0000-0000-000000000003");

    [Fact]
    public async Task Migration_creates_direct_pair_and_get_or_create_is_idempotent()
    {
        var provider = await fixture.CreateScopeAsync();
        await using var providerLifetime = provider;
        using var scope = provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var actor = Actor(TenantA, ObjectA, "Alice");
        var other = new ChatParticipant(TenantB, ObjectB);

        var first = await repository.CreateDirectAsync(actor, other, CancellationToken.None);
        var second = await repository.CreateDirectAsync(actor, other, CancellationToken.None);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(first.Value!.Id, second.Value!.Id);
        Assert.Equal(ChatConversationType.Direct, first.Value.Type);
        Assert.Equal(2, first.Value.Participants.Count);
        Assert.Contains(first.Value.Participants, participant => participant.DisplayName == "Alice");
        Assert.Contains(first.Value.Participants, participant => participant.DisplayName == "Bob");
        Assert.Null(first.Value.LastMessage);
        Assert.Equal(0, first.Value.UnreadCount);
    }

    [Fact]
    public async Task Staff_directory_query_returns_only_active_case_insensitive_matches()
    {
        var provider = await fixture.CreateScopeAsync();
        await using var _ = provider;
        using var scope = provider.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IStaffDirectoryStore>();
        var query = scope.ServiceProvider.GetRequiredService<IStaffDirectoryQuery>();
        var observedAt = DateTimeOffset.UtcNow;
        var active = StaffDirectoryEntry.TryCreate(
            TenantA,
            ObjectA,
            "Alice",
            BusinessRole.Employee,
            [],
            out var activeEntry);
        var inactive = StaffDirectoryEntry.TryCreate(
            TenantB,
            ObjectB,
            "Alicia",
            BusinessRole.Employee,
            [],
            out var inactiveEntry);

        Assert.True(active);
        Assert.True(inactive);
        await store.UpsertAsync(activeEntry!, observedAt, CancellationToken.None);
        await store.UpsertAsync(inactiveEntry!, observedAt, CancellationToken.None);
        await store.DeactivateMissingAsync(
            new HashSet<(Guid TenantId, Guid ObjectId)> { (TenantA, ObjectA) },
            observedAt,
            CancellationToken.None);

        var result = await query.SearchAsync(
            new StaffDirectorySearchQuery("ALI", 1, 25),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.Value!.TotalCount);
        Assert.Equal("Alice", result.Value.Items.Single().DisplayName);
        Assert.Equal(TenantA, result.Value.Items.Single().TenantId);
        Assert.Equal(ObjectA, result.Value.Items.Single().ObjectId);
    }

    [Fact]
    public async Task Messages_are_ordered_idempotent_and_have_monotonic_read_cursor()
    {
        var provider = await fixture.CreateScopeAsync();
        await using var _ = provider;
        using var scope = provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var actor = Actor(TenantA, ObjectA, "Alice");
        var conversation = (await repository.CreateDirectAsync(
            actor,
            new ChatParticipant(TenantB, ObjectB),
            CancellationToken.None)).Value!;
        var clientId = Guid.Parse("83000000-0000-4000-8000-000000000001");

        var first = await repository.SendAsync(
            actor,
            conversation.Id,
            new SendChatMessageCommand(clientId, "hello", []),
            CancellationToken.None);
        var replay = await repository.SendAsync(
            actor,
            conversation.Id,
            new SendChatMessageCommand(clientId, "hello", []),
            CancellationToken.None);
        var second = await repository.SendAsync(
            actor,
            conversation.Id,
            new SendChatMessageCommand(
                Guid.Parse("83000000-0000-4000-8000-000000000002"),
                "world",
                []),
            CancellationToken.None);

        Assert.True(first.Succeeded);
        Assert.True(replay.Succeeded);
        Assert.Equal(first.Value!.Id, replay.Value!.Id);
        Assert.Equal(1, first.Value.Sequence);
        Assert.Equal(2, second.Value!.Sequence);

        var listedBeforeRead = await repository.ListForMemberAsync(actor, CancellationToken.None);
        var listedConversation = listedBeforeRead.Value!.Single();
        Assert.Equal(2, listedConversation.UnreadCount);
        Assert.Equal("world", listedConversation.LastMessage!.Body);
        Assert.Equal(2, listedConversation.LastMessage.Sequence);
        Assert.Equal("Bob", listedConversation.Participants.Single(participant =>
            participant.ObjectId == ObjectB).DisplayName);

        var history = await repository.ListMessagesAsync(actor, conversation.Id, null, 100, CancellationToken.None);
        Assert.Equal([1L, 2L], history.Value!.Select(message => message.Sequence));
        var recovered = await repository.ListMessagesAsync(actor, conversation.Id, null, 1, 100, CancellationToken.None);
        Assert.Equal([2L], recovered.Value!.Select(message => message.Sequence));
        var ambiguous = await repository.ListMessagesAsync(actor, conversation.Id, 1, 1, 100, CancellationToken.None);
        Assert.Equal(ChatOperationStatus.Validation, ambiguous.Status);

        Assert.True((await repository.MarkReadAsync(
            actor,
            conversation.Id,
            new MarkChatReadCommand(1),
            CancellationToken.None)).Succeeded);
        Assert.True((await repository.MarkReadAsync(
            actor,
            conversation.Id,
            new MarkChatReadCommand(0),
            CancellationToken.None)).Succeeded);
        var listed = await repository.ListForMemberAsync(actor, CancellationToken.None);
        Assert.Equal(1, listed.Value!.Single().LastReadSequence);
        Assert.Equal(1, listed.Value!.Single().UnreadCount);
    }

    [Fact]
    public async Task Concurrent_direct_creation_returns_one_persisted_conversation()
    {
        var provider = await fixture.CreateScopeAsync();
        await using var providerLifetime = provider;
        var actor = Actor(TenantA, ObjectA, "Alice");
        var other = new ChatParticipant(TenantB, ObjectB);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(async iteration =>
            {
                await using var scope = provider.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
                return await repository.CreateDirectAsync(actor, other, CancellationToken.None);
            }));

        Assert.All(results, result => Assert.True(result.Succeeded));
        Assert.Single(results.Select(result => result.Value!.Id).Distinct());
    }

    [Fact]
    public async Task Group_owner_admin_and_membership_rules_are_enforced()
    {
        var provider = await fixture.CreateScopeAsync();
        await using var _ = provider;
        using var scope = provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var audience = scope.ServiceProvider.GetRequiredService<IChatRealtimeAudience>();
        var actor = Actor(TenantA, ObjectA, "Alice");
        var bob = new ChatParticipant(TenantB, ObjectB);
        var carol = new ChatParticipant(TenantC, ObjectC);
        var group = (await repository.CreateGroupAsync(
            actor,
            new CreateGroupConversationCommand("Project", [bob]),
            CancellationToken.None)).Value!;

        Assert.Equal(ChatMembershipRole.Owner, group.MembershipRole);
        Assert.Equal(
            ["Alice", "Bob"],
            group.Participants.Select(participant => participant.DisplayName).ToArray());
        Assert.True((await repository.AddMemberAsync(
            actor,
            group.Id,
            new AddChatMemberCommand(carol),
            CancellationToken.None)).Succeeded);
        var audienceBeforeRemoval = await audience.ListActiveUserIdsAsync(group.Id, CancellationToken.None);
        Assert.Contains(ChatUserIdentity.FromIds(TenantC, ObjectC), audienceBeforeRemoval);
        Assert.True((await repository.TransferOwnershipAsync(
            actor,
            group.Id,
            new TransferChatOwnershipCommand(bob),
            CancellationToken.None)).Succeeded);
        var nonOwner = await repository.RemoveMemberAsync(
            Actor(TenantC, ObjectC, "Carol"),
            group.Id,
            bob,
            CancellationToken.None);
        Assert.Equal(ChatOperationStatus.Conflict, nonOwner.Status);
        var bobActor = Actor(TenantB, ObjectB, "Bob");
        Assert.True((await repository.RemoveMemberAsync(bobActor, group.Id, carol, CancellationToken.None)).Succeeded);
        var audienceAfterRemoval = await audience.ListActiveUserIdsAsync(group.Id, CancellationToken.None);
        Assert.DoesNotContain(ChatUserIdentity.FromIds(TenantC, ObjectC), audienceAfterRemoval);
        var removedHistory = await repository.ListMessagesAsync(
            Actor(TenantC, ObjectC, "Carol"),
            group.Id,
            null,
            50,
            CancellationToken.None);
        Assert.Equal(ChatOperationStatus.NotFound, removedHistory.Status);
    }

    [Fact]
    public async Task Authors_can_edit_and_delete_only_within_version_and_membership_scope()
    {
        var provider = await fixture.CreateScopeAsync();
        await using var _ = provider;
        using var scope = provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var actor = Actor(TenantA, ObjectA, "Alice");
        var conversation = (await repository.CreateDirectAsync(
            actor,
            new ChatParticipant(TenantB, ObjectB),
            CancellationToken.None)).Value!;
        var message = (await repository.SendAsync(
            actor,
            conversation.Id,
            new SendChatMessageCommand(
                Guid.Parse("83000000-0000-4000-8000-000000000003"),
                "original",
                []),
            CancellationToken.None)).Value!;

        var stale = await repository.EditAsync(
            actor,
            conversation.Id,
            message.Id,
            new EditChatMessageCommand("changed", message.RowVersion + 1),
            CancellationToken.None);
        Assert.Equal(ChatOperationStatus.Conflict, stale.Status);

        var edited = await repository.EditAsync(
            actor,
            conversation.Id,
            message.Id,
            new EditChatMessageCommand("changed", message.RowVersion),
            CancellationToken.None);
        Assert.True(edited.Succeeded);
        Assert.Equal("changed", edited.Value!.Body);

        var other = await repository.DeleteAsync(
            Actor(TenantB, ObjectB, "Bob"),
            conversation.Id,
            message.Id,
            edited.Value.RowVersion,
            CancellationToken.None);
        Assert.Equal(ChatOperationStatus.Conflict, other.Status);
        Assert.True((await repository.DeleteAsync(
            actor,
            conversation.Id,
            message.Id,
            edited.Value.RowVersion,
            CancellationToken.None)).Succeeded);
    }

    private static ChatActor Actor(Guid tenantId, Guid objectId, string displayName) =>
        new(tenantId, objectId, displayName);
}
