using System.Data.Common;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Infrastructure;
using A.Square.InternalSystem.Chat.Persistence;
using A.Square.InternalSystem.FileStorage;
using A.Square.InternalSystem.FileStorage.Persistence.Configuration;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ChatFeatureIntegrationTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Private_conversations_hide_messages_and_unread_state_from_a_non_member_including_the_ceo()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var clock = new AdjustableTimeProvider(DateTimeOffset.Parse("2026-09-13T12:00:00Z"));
        await using var services = CreateChatServices(database, clock);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var created = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Private launch", [new ChatParticipant(bob.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(created.Succeeded);

        var sent = await repository.SendAsync(
            Actor(alice),
            created.Value!.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "Sensitive launch note", []),
            TestContext.Current.CancellationToken);
        Assert.True(sent.Succeeded);
        Assert.Equal(1, sent.Value!.Sequence);

        var ceoConversations = await repository.ListForMemberAsync(Actor(ceo), false, TestContext.Current.CancellationToken);
        Assert.True(ceoConversations.Succeeded);
        Assert.Empty(ceoConversations.Value!);

        var ceoMessages = await repository.ListMessagesAsync(
            Actor(ceo), created.Value.Id, null, null, 50, TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.NotFound, ceoMessages.Status);

        var bobMessages = await repository.ListMessagesAsync(
            Actor(bob), created.Value.Id, null, null, 50, TestContext.Current.CancellationToken);
        Assert.True(bobMessages.Succeeded);
        Assert.Single(bobMessages.Value!);
        Assert.Equal("Sensitive launch note", bobMessages.Value![0].Body);

        var nonSenderEdit = await repository.EditAsync(
            Actor(bob), created.Value.Id, sent.Value.Id,
            new EditChatMessageCommand("Attempted edit", sent.Value.RowVersion),
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.Conflict, nonSenderEdit.Status);

        var edited = await repository.EditAsync(
            Actor(alice), created.Value.Id, sent.Value.Id,
            new EditChatMessageCommand("Updated launch note", sent.Value.RowVersion),
            TestContext.Current.CancellationToken);
        Assert.True(edited.Succeeded);
        Assert.Equal("Updated launch note", edited.Value!.Body);

        clock.Advance(ChatMessageRules.EditDeleteWindow.Add(TimeSpan.FromSeconds(1)));
        var expiredDelete = await repository.DeleteAsync(
            Actor(alice), created.Value.Id, sent.Value.Id, edited.Value.RowVersion,
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.Conflict, expiredDelete.Status);

        var markedRead = await repository.MarkReadAsync(
            Actor(bob), created.Value.Id, new MarkChatReadCommand(1), TestContext.Current.CancellationToken);
        Assert.True(markedRead.Succeeded);
    }

    [Fact]
    public async Task Group_owner_and_administrator_rules_preserve_membership_history_and_private_visibility()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Delivery", [new ChatParticipant(bob.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);

        var appointAdministrator = await repository.ChangeMemberRoleAsync(
            Actor(alice), group.Value!.Id, new ChatParticipant(bob.Id),
            new ChangeChatMemberRoleCommand(ChatMembershipRole.Administrator), TestContext.Current.CancellationToken);
        Assert.True(appointAdministrator.Succeeded);
        var administratorCannotAppoint = await repository.AddMemberAsync(
            Actor(bob), group.Value.Id, new AddChatMemberCommand(new ChatParticipant(ceo.Id)), TestContext.Current.CancellationToken);
        Assert.True(administratorCannotAppoint!.Succeeded);

        var administratorCannotChangeRoles = await repository.ChangeMemberRoleAsync(
            Actor(bob), group.Value.Id, new ChatParticipant(ceo.Id),
            new ChangeChatMemberRoleCommand(ChatMembershipRole.Administrator), TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.Conflict, administratorCannotChangeRoles.Status);

        var transfer = await repository.TransferOwnershipAsync(
            Actor(alice), group.Value.Id, new TransferChatOwnershipCommand(new ChatParticipant(bob.Id)), TestContext.Current.CancellationToken);
        Assert.True(transfer.Succeeded);

        var removeFormerOwner = await repository.RemoveMemberAsync(
            Actor(bob), group.Value.Id, new ChatParticipant(alice.Id), TestContext.Current.CancellationToken);
        Assert.True(removeFormerOwner.Succeeded);

        var formerOwnerView = await repository.ListForMemberAsync(Actor(alice), false, TestContext.Current.CancellationToken);
        Assert.True(formerOwnerView.Succeeded);
        Assert.Empty(formerOwnerView.Value!);

        var rejoin = await repository.AddMemberAsync(
            Actor(bob), group.Value.Id, new AddChatMemberCommand(new ChatParticipant(alice.Id)), TestContext.Current.CancellationToken);
        Assert.True(rejoin.Succeeded);

        var members = await database.Database.SqlQueryRaw<long>(
                "SELECT count(*)::bigint AS \"Value\" FROM internal.chat_conversation_members WHERE conversation_id = {0} AND employee_id = {1}",
                group.Value.Id,
                alice.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2L, members);
    }

    [Fact]
    public async Task Conversation_list_uses_constant_query_count_for_multiple_conversations()
    {
        var commands = new CountingCommandInterceptor();
        await using var database = _testDatabase.CreateDbContext(commands);
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var direct = await repository.CreateDirectAsync(
            Actor(alice),
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);
        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Query count", [new ChatParticipant(ceo.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(direct.Succeeded);
        Assert.True(group.Succeeded);
        Assert.True((await repository.SendAsync(
            Actor(alice),
            direct.Value!.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "direct", []),
            TestContext.Current.CancellationToken)).Succeeded);
        Assert.True((await repository.SendAsync(
            Actor(alice),
            group.Value!.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "group", []),
            TestContext.Current.CancellationToken)).Succeeded);

        commands.Reset();
        var conversations = await repository.ListForMemberAsync(
            Actor(alice),
            includeArchived: false,
            TestContext.Current.CancellationToken);

        Assert.True(conversations.Succeeded);
        Assert.Equal(2, conversations.Value!.Count);
        Assert.Equal(5, commands.ReaderCount);
    }

    [Fact]
    public async Task Rejoined_member_cannot_download_attachment_from_before_visibility_point()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var storage = new RecordingFileStorage();
        var scanner = new FixedAttachmentScanner(ChatAttachmentScanDisposition.Clean);
        await using var services = CreateChatServices(database, TimeProvider.System, storage, scanner);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();
        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Attachment visibility", [new ChatParticipant(bob.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);

        await using var content = new MemoryStream("before join"u8.ToArray());
        var upload = await attachments.UploadAsync(
            Actor(alice),
            group.Value!.Id,
            new ChatAttachmentUpload(content, "before.txt", "text/plain", content.Length),
            TestContext.Current.CancellationToken);
        Assert.True(upload.Succeeded);
        var sent = await repository.SendAsync(
            Actor(alice),
            group.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), null, [upload.Value!.AttachmentId]),
            TestContext.Current.CancellationToken);
        Assert.True(sent.Succeeded);
        Assert.True((await repository.AddMemberAsync(
            Actor(alice),
            group.Value.Id,
            new AddChatMemberCommand(new ChatParticipant(ceo.Id)),
            TestContext.Current.CancellationToken)).Succeeded);

        var hidden = await attachments.DownloadAsync(
            Actor(ceo),
            group.Value.Id,
            upload.Value.AttachmentId,
            TestContext.Current.CancellationToken);

        Assert.Equal(ChatOperationStatus.NotFound, hidden.Status);
    }

    [Fact]
    public async Task Stale_conversation_mutations_return_conflict_without_partial_role_changes()
    {
        Guid conversationId;
        Employee alice;
        Employee bob;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            (alice, bob, _) = await SeedEmployeesAsync(setup);
            await using var setupServices = CreateChatServices(setup, TimeProvider.System);
            using var setupScope = setupServices.CreateScope();
            var setupRepository = setupScope.ServiceProvider.GetRequiredService<IChatRepository>();
            var group = await setupRepository.CreateGroupAsync(
                Actor(alice),
                new CreateGroupConversationCommand("Concurrency", [new ChatParticipant(bob.Id)]),
                TestContext.Current.CancellationToken);
            Assert.True(group.Succeeded);
            conversationId = group.Value!.Id;
        }

        await using var firstDatabase = _testDatabase.CreateDbContext();
        await using var staleDatabase = _testDatabase.CreateDbContext();
        _ = await firstDatabase.Set<ChatConversationEntity>()
            .Include(conversation => conversation.Members)
            .SingleAsync(
                conversation => conversation.Id == conversationId,
                TestContext.Current.CancellationToken);
        _ = await staleDatabase.Set<ChatConversationEntity>()
            .Include(conversation => conversation.Members)
            .SingleAsync(
                conversation => conversation.Id == conversationId,
                TestContext.Current.CancellationToken);
        await using var firstServices = CreateChatServices(firstDatabase, TimeProvider.System);
        await using var staleServices = CreateChatServices(staleDatabase, TimeProvider.System);
        using var firstScope = firstServices.CreateScope();
        using var staleScope = staleServices.CreateScope();
        var firstRepository = firstScope.ServiceProvider.GetRequiredService<IChatRepository>();
        var staleRepository = staleScope.ServiceProvider.GetRequiredService<IChatRepository>();

        var roleChanged = await firstRepository.ChangeMemberRoleAsync(
            Actor(alice),
            conversationId,
            new ChatParticipant(bob.Id),
            new ChangeChatMemberRoleCommand(ChatMembershipRole.Administrator),
            TestContext.Current.CancellationToken);
        var staleTransfer = await staleRepository.TransferOwnershipAsync(
            Actor(alice),
            conversationId,
            new TransferChatOwnershipCommand(new ChatParticipant(bob.Id)),
            TestContext.Current.CancellationToken);

        Assert.True(roleChanged.Succeeded);
        Assert.Equal(ChatOperationStatus.Conflict, staleTransfer.Status);
        Assert.Equal("ASQ-CHAT-STALE-CONVERSATION", staleTransfer.ErrorCode);

        await using var verification = _testDatabase.CreateDbContext();
        var roles = await verification.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .Where(member => member.ConversationId == conversationId && member.LeftAt == null)
            .ToDictionaryAsync(
                member => member.EmployeeId,
                member => member.MembershipRole,
                TestContext.Current.CancellationToken);
        Assert.Equal(ChatMembershipRole.Owner, roles[alice.Id]);
        Assert.Equal(ChatMembershipRole.Administrator, roles[bob.Id]);
    }

    [Fact]
    public async Task Concurrent_read_cursor_updates_never_regress()
    {
        Guid conversationId;
        long firstSequence;
        long secondSequence;
        Employee alice;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var seeded = await SeedEmployeesAsync(setup);
            alice = seeded.Alice;
            await using var setupServices = CreateChatServices(setup, TimeProvider.System);
            using var setupScope = setupServices.CreateScope();
            var setupRepository = setupScope.ServiceProvider.GetRequiredService<IChatRepository>();
            var direct = await setupRepository.CreateDirectAsync(
                Actor(alice),
                new ChatParticipant(seeded.Bob.Id),
                TestContext.Current.CancellationToken);
            Assert.True(direct.Succeeded);
            conversationId = direct.Value!.Id;
            var first = await setupRepository.SendAsync(
                Actor(seeded.Bob),
                conversationId,
                new SendChatMessageCommand(Guid.NewGuid(), "one", []),
                TestContext.Current.CancellationToken);
            var second = await setupRepository.SendAsync(
                Actor(seeded.Bob),
                conversationId,
                new SendChatMessageCommand(Guid.NewGuid(), "two", []),
                TestContext.Current.CancellationToken);
            Assert.True(first.Succeeded);
            Assert.True(second.Succeeded);
            firstSequence = first.Value!.Sequence;
            secondSequence = second.Value!.Sequence;
        }

        await using var firstDatabase = _testDatabase.CreateDbContext();
        await using var secondDatabase = _testDatabase.CreateDbContext();
        await using var firstServices = CreateChatServices(firstDatabase, TimeProvider.System);
        await using var secondServices = CreateChatServices(secondDatabase, TimeProvider.System);
        using var firstScope = firstServices.CreateScope();
        using var secondScope = secondServices.CreateScope();
        var firstRepository = firstScope.ServiceProvider.GetRequiredService<IChatRepository>();
        var secondRepository = secondScope.ServiceProvider.GetRequiredService<IChatRepository>();

        var updates = await Task.WhenAll(
            firstRepository.MarkReadAsync(
                Actor(alice),
                conversationId,
                new MarkChatReadCommand(firstSequence),
                TestContext.Current.CancellationToken),
            secondRepository.MarkReadAsync(
                Actor(alice),
                conversationId,
                new MarkChatReadCommand(secondSequence),
                TestContext.Current.CancellationToken));

        Assert.All(updates, update => Assert.True(update.Succeeded));
        await using var verification = _testDatabase.CreateDbContext();
        var cursor = await verification.Set<ChatConversationMemberEntity>()
            .Where(member => member.ConversationId == conversationId
                && member.EmployeeId == alice.Id
                && member.LeftAt == null)
            .Select(member => member.LastReadSequence)
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(secondSequence, cursor);
    }

    [Fact]
    public async Task Concurrent_member_add_returns_one_success_and_one_conflict()
    {
        Guid conversationId;
        Employee alice;
        Employee ceo;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var seeded = await SeedEmployeesAsync(setup);
            alice = seeded.Alice;
            ceo = seeded.Ceo;
            await using var setupServices = CreateChatServices(setup, TimeProvider.System);
            using var setupScope = setupServices.CreateScope();
            var setupRepository = setupScope.ServiceProvider.GetRequiredService<IChatRepository>();
            var group = await setupRepository.CreateGroupAsync(
                Actor(alice),
                new CreateGroupConversationCommand("Concurrent add", [new ChatParticipant(seeded.Bob.Id)]),
                TestContext.Current.CancellationToken);
            Assert.True(group.Succeeded);
            conversationId = group.Value!.Id;
        }

        await using var firstDatabase = _testDatabase.CreateDbContext();
        await using var secondDatabase = _testDatabase.CreateDbContext();
        await using var firstServices = CreateChatServices(firstDatabase, TimeProvider.System);
        await using var secondServices = CreateChatServices(secondDatabase, TimeProvider.System);
        using var firstScope = firstServices.CreateScope();
        using var secondScope = secondServices.CreateScope();
        var command = new AddChatMemberCommand(new ChatParticipant(ceo.Id));
        var results = await Task.WhenAll(
            firstScope.ServiceProvider.GetRequiredService<IChatRepository>().AddMemberAsync(
                Actor(alice),
                conversationId,
                command,
                TestContext.Current.CancellationToken),
            secondScope.ServiceProvider.GetRequiredService<IChatRepository>().AddMemberAsync(
                Actor(alice),
                conversationId,
                command,
                TestContext.Current.CancellationToken));

        Assert.Single(results, result => result.Succeeded);
        Assert.Single(results, result => result.Status == ChatOperationStatus.Conflict);
        await using var verification = _testDatabase.CreateDbContext();
        var activeRows = await verification.Set<ChatConversationMemberEntity>().CountAsync(
            member => member.ConversationId == conversationId
                && member.EmployeeId == ceo.Id
                && member.LeftAt == null,
            TestContext.Current.CancellationToken);
        Assert.Equal(1, activeRows);
    }

    [Fact]
    public async Task Archive_is_per_member_idempotent_and_not_a_lock()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var direct = await repository.CreateDirectAsync(
            Actor(alice), new ChatParticipant(bob.Id), TestContext.Current.CancellationToken);
        Assert.True(direct.Succeeded);
        var conversationId = direct.Value!.Id;
        var hello = await repository.SendAsync(
            Actor(bob), conversationId, new SendChatMessageCommand(Guid.NewGuid(), "hello", []),
            TestContext.Current.CancellationToken);
        Assert.True(hello.Succeeded);

        Assert.True((await repository.ArchiveAsync(Actor(alice), conversationId, TestContext.Current.CancellationToken)).Succeeded);
        Assert.True((await repository.ArchiveAsync(Actor(alice), conversationId, TestContext.Current.CancellationToken)).Succeeded);

        var aliceInbox = await repository.ListForMemberAsync(Actor(alice), false, TestContext.Current.CancellationToken);
        Assert.Empty(aliceInbox.Value!);
        var aliceAll = await repository.ListForMemberAsync(Actor(alice), true, TestContext.Current.CancellationToken);
        Assert.True(Assert.Single(aliceAll.Value!).IsArchived);
        var bobInbox = await repository.ListForMemberAsync(Actor(bob), false, TestContext.Current.CancellationToken);
        Assert.False(Assert.Single(bobInbox.Value!).IsArchived);

        // Archive is a personal view flag, not a lock: the archiving member can still read,
        // mark read and replay events without unarchiving.
        var messages = await repository.ListMessagesAsync(
            Actor(alice), conversationId, null, 50, TestContext.Current.CancellationToken);
        Assert.Equal("hello", Assert.Single(messages.Value!).Body);
        Assert.True((await repository.MarkReadAsync(
            Actor(alice), conversationId, new MarkChatReadCommand(hello.Value!.Sequence),
            TestContext.Current.CancellationToken)).Succeeded);
        Assert.True((await repository.ListEventsAsync(
            Actor(alice), conversationId, 0, 100, TestContext.Current.CancellationToken)).Succeeded);
        Assert.Empty((await repository.ListForMemberAsync(
            Actor(alice), false, TestContext.Current.CancellationToken)).Value!);

        var outsider = await repository.ArchiveAsync(Actor(ceo), conversationId, TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.NotFound, outsider.Status);

        Assert.True((await repository.UnarchiveAsync(Actor(alice), conversationId, TestContext.Current.CancellationToken)).Succeeded);
        Assert.True((await repository.UnarchiveAsync(Actor(alice), conversationId, TestContext.Current.CancellationToken)).Succeeded);
        Assert.False(Assert.Single((await repository.ListForMemberAsync(
            Actor(alice), false, TestContext.Current.CancellationToken)).Value!).IsArchived);
    }

    [Fact]
    public async Task Sending_a_message_unarchives_the_conversation_for_every_active_member()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Wake up", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);
        var conversationId = group.Value!.Id;
        foreach (var member in new[] { alice, bob, ceo })
        {
            Assert.True((await repository.ArchiveAsync(
                Actor(member), conversationId, TestContext.Current.CancellationToken)).Succeeded);
            Assert.Empty((await repository.ListForMemberAsync(
                Actor(member), false, TestContext.Current.CancellationToken)).Value!);
        }

        // The sender was archived too, so sending must unarchive the sender and everyone else.
        Assert.True((await repository.SendAsync(
            Actor(ceo), conversationId, new SendChatMessageCommand(Guid.NewGuid(), "wake up", []),
            TestContext.Current.CancellationToken)).Succeeded);

        foreach (var member in new[] { alice, bob, ceo })
        {
            var inbox = await repository.ListForMemberAsync(
                Actor(member), false, TestContext.Current.CancellationToken);
            Assert.False(Assert.Single(inbox.Value!, conversation => conversation.Id == conversationId).IsArchived);
        }
    }

    [Fact]
    public async Task Reopening_a_direct_conversation_reuses_it_and_unarchives_only_for_the_caller()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var direct = await repository.CreateDirectAsync(
            Actor(alice), new ChatParticipant(bob.Id), TestContext.Current.CancellationToken);
        Assert.True(direct.Succeeded);
        var conversationId = direct.Value!.Id;
        Assert.True((await repository.ArchiveAsync(Actor(alice), conversationId, TestContext.Current.CancellationToken)).Succeeded);
        Assert.True((await repository.ArchiveAsync(Actor(bob), conversationId, TestContext.Current.CancellationToken)).Succeeded);

        var reopened = await repository.CreateDirectAsync(
            Actor(alice), new ChatParticipant(bob.Id), TestContext.Current.CancellationToken);

        Assert.True(reopened.Succeeded);
        Assert.Equal(conversationId, reopened.Value!.Id);
        Assert.False(reopened.Value.IsArchived);
        Assert.Equal(conversationId, Assert.Single((await repository.ListForMemberAsync(
            Actor(alice), false, TestContext.Current.CancellationToken)).Value!).Id);
        Assert.Empty((await repository.ListForMemberAsync(
            Actor(bob), false, TestContext.Current.CancellationToken)).Value!);
        var directRows = await database.Database.SqlQueryRaw<long>(
                "SELECT count(*)::bigint AS \"Value\" FROM internal.chat_conversations WHERE conversation_type = 'Direct'")
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1L, directRows);
    }

    [Fact]
    public async Task Member_archive_migration_backfills_active_members_and_keeps_legacy_column()
    {
        await using var legacy = await fixture.CreateTestDatabaseAsync(
            TestContext.Current.CancellationToken, migrate: false);
        await using var database = legacy.CreateDbContext();
        await MigrateToAsync(database, PreArchiveMigration);
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var archivedAt = DateTimeOffset.Parse("2026-09-01T10:00:00Z");
        var archivedDirect = Guid.NewGuid();
        var openGroup = Guid.NewGuid();
        var archivedGroup = Guid.NewGuid();
        await InsertLegacyConversationAsync(database, archivedDirect, "Direct", null, alice.Id, alice.Id, bob.Id, archivedAt);
        await InsertLegacyConversationAsync(database, openGroup, "Group", "Open", alice.Id, null, null, null);
        await InsertLegacyConversationAsync(database, archivedGroup, "Group", "Archived", alice.Id, null, null, archivedAt);
        await InsertLegacyMemberAsync(database, archivedDirect, alice.Id, "Member", leftAt: null);
        await InsertLegacyMemberAsync(database, archivedDirect, bob.Id, "Member", leftAt: null);
        await InsertLegacyMemberAsync(database, openGroup, alice.Id, "Owner", leftAt: null);
        await InsertLegacyMemberAsync(database, openGroup, bob.Id, "Member", leftAt: null);
        await InsertLegacyMemberAsync(database, archivedGroup, alice.Id, "Owner", leftAt: null);
        await InsertLegacyMemberAsync(database, archivedGroup, bob.Id, "Member", leftAt: DateTimeOffset.UtcNow);
        await InsertLegacyMemberAsync(database, archivedGroup, ceo.Id, "Member", leftAt: null);

        await database.Database.MigrateAsync(TestContext.Current.CancellationToken);

        var archivedMembers = await database.Database.SqlQueryRaw<string>(
                "SELECT conversation_id::text || ':' || employee_id::text AS \"Value\" FROM internal.chat_conversation_members WHERE archived_at IS NOT NULL")
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            new[]
            {
                $"{archivedDirect}:{alice.Id}",
                $"{archivedDirect}:{bob.Id}",
                $"{archivedGroup}:{alice.Id}",
                $"{archivedGroup}:{ceo.Id}",
            }.Order(),
            archivedMembers.Order());
        var legacyColumnKept = await database.Database.SqlQueryRaw<long>(
                "SELECT count(*)::bigint AS \"Value\" FROM internal.chat_conversations WHERE archived_at IS NOT NULL")
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2L, legacyColumnKept);
    }

    [Fact]
    public async Task Member_archive_migration_aborts_with_a_clear_message_on_duplicate_direct_pairs()
    {
        await using var legacy = await fixture.CreateTestDatabaseAsync(
            TestContext.Current.CancellationToken, migrate: false);
        await using var database = legacy.CreateDbContext();
        await MigrateToAsync(database, PreArchiveMigration);
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        // Legal under the old index: one archived and one active direct conversation for a pair.
        await InsertLegacyConversationAsync(
            database, Guid.NewGuid(), "Direct", null, alice.Id, alice.Id, bob.Id, DateTimeOffset.Parse("2026-09-01T10:00:00Z"));
        await InsertLegacyConversationAsync(
            database, Guid.NewGuid(), "Direct", null, alice.Id, alice.Id, bob.Id, null);

        var failure = await Assert.ThrowsAnyAsync<Exception>(
            () => database.Database.MigrateAsync(TestContext.Current.CancellationToken));

        Assert.Contains("AddChatMemberArchive aborted", failure.ToString(), StringComparison.Ordinal);
        var applied = await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(applied, id => id.EndsWith("_AddChatMemberArchive", StringComparison.Ordinal));

        // The failed migration rolled back completely (DDL is transactional): the old shape is intact.
        Assert.Equal("1", await IndexCountAsync(database, "ux_chat_conversations_active_direct_pair"));
        Assert.Equal("0", await IndexCountAsync(database, "ux_chat_conversations_direct_pair"));
        Assert.Equal("0", await ArchivedColumnCountAsync(database));

        // After the data is fixed, re-running the migration succeeds.
        await database.Database.ExecuteSqlRawAsync(
            "DELETE FROM internal.chat_conversations WHERE archived_at IS NOT NULL",
            TestContext.Current.CancellationToken);
        await database.Database.MigrateAsync(TestContext.Current.CancellationToken);
        Assert.Equal("1", await ArchivedColumnCountAsync(database));
        Assert.Equal("1", await IndexCountAsync(database, "ux_chat_conversations_direct_pair"));
    }

    [Fact]
    public async Task Member_archive_and_storage_removed_migrations_roll_back_and_reapply_cleanly()
    {
        await using var databaseHandle = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);
        await using var database = databaseHandle.CreateDbContext();
        Assert.Equal("1", await ArchivedColumnCountAsync(database));

        await MigrateToAsync(database, PreArchiveMigration);

        Assert.Equal("0", await ArchivedColumnCountAsync(database));
        Assert.Equal("1", await IndexCountAsync(database, "ux_chat_conversations_active_direct_pair"));
        Assert.Equal("0", await IndexCountAsync(database, "ux_chat_conversations_direct_pair"));
        Assert.Equal("0", await ScalarAsync(database,
            "SELECT count(*)::text AS \"Value\" FROM information_schema.columns WHERE table_schema = 'internal' AND table_name = 'chat_attachments' AND column_name = 'storage_removed_at'"));

        await database.Database.MigrateAsync(TestContext.Current.CancellationToken);

        Assert.Equal("1", await ArchivedColumnCountAsync(database));
        Assert.Equal("1", await IndexCountAsync(database, "ux_chat_conversations_direct_pair"));
    }

    private static Task<string> IndexCountAsync(InternalSystemDbContext database, string indexName) =>
        ScalarAsync(database, "SELECT count(*)::text AS \"Value\" FROM pg_indexes WHERE schemaname = 'internal' AND indexname = {0}", indexName);

    private static Task<string> ArchivedColumnCountAsync(InternalSystemDbContext database) =>
        ScalarAsync(database,
            "SELECT count(*)::text AS \"Value\" FROM information_schema.columns WHERE table_schema = 'internal' AND table_name = 'chat_conversation_members' AND column_name = 'archived_at'");

    private const string PreArchiveMigration = "20260919120000_ExpandNotificationOutboxAggregateTypes";

    private static Task MigrateToAsync(InternalSystemDbContext database, string targetMigration) =>
        Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions
            .GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(database.Database)
            .MigrateAsync(targetMigration, TestContext.Current.CancellationToken);

    private static Task InsertLegacyConversationAsync(
        InternalSystemDbContext database,
        Guid id,
        string type,
        string? title,
        Guid createdBy,
        Guid? first,
        Guid? second,
        DateTimeOffset? archivedAt) =>
        database.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO internal.chat_conversations
                (id, conversation_type, title, created_by_employee_id, direct_first_employee_id,
                 direct_second_employee_id, archived_at, created_at, row_version)
            VALUES ({0}, {1}, {2}::varchar, {3},
                    LEAST({4}::uuid, {5}::uuid), GREATEST({4}::uuid, {5}::uuid),
                    {6}::timestamptz, now(), 0)
            """,
            [id, type, title!, createdBy, first!, second!, archivedAt!],
            TestContext.Current.CancellationToken);

    private static Task InsertLegacyMemberAsync(
        InternalSystemDbContext database,
        Guid conversationId,
        Guid employeeId,
        string role,
        DateTimeOffset? leftAt) =>
        database.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO internal.chat_conversation_members
                (id, conversation_id, employee_id, display_name_snapshot, member_role,
                 added_by_employee_id, joined_at, left_at, visible_from_sequence, last_read_sequence, created_at)
            VALUES ({0}, {1}, {2}, 'legacy', {3}, {2}, now() - interval '1 day', {4}::timestamptz, 0, 0, now())
            """,
            [Guid.NewGuid(), conversationId, employeeId, role, leftAt!],
            TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("Production", null, null, "1048576", null, "virus scanner")]
    [InlineData("Production", "Development", null, "1048576", null, "virus scanner")]
    [InlineData("Production", "Bogus", "clamd", "1048576", null, "virus scanner")]
    [InlineData("Production", "ClamAv", null, "1048576", null, "Host")]
    [InlineData("Production", "ClamAv", "clamd", "1048576", "ClamAvChatAttachmentScanner", null)]
    [InlineData("Development", null, null, "1048576", "DevelopmentChatAttachmentScanner", null)]
    [InlineData("Testing", "Development", null, "1048576", "DevelopmentChatAttachmentScanner", null)]
    [InlineData("Production", null, null, "0", null, null)]
    public void Chat_attachment_scanner_configuration_is_validated_at_startup(
        string environment,
        string? provider,
        string? host,
        string maxBytes,
        string? expectedScanner,
        string? expectedError)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Chat:Persistence:Enabled"] = "true",
            ["Chat:Attachments:MaxBytes"] = maxBytes,
            ["Chat:Attachments:Scanner:Provider"] = provider,
            ["Chat:Attachments:Scanner:Host"] = host,
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        var hostEnvironment = new TestHostEnvironment(environment);

        if (expectedError is not null)
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                services.AddInternalChatInfrastructure(configuration, hostEnvironment));
            Assert.Contains(expectedError, exception.Message, StringComparison.Ordinal);
            return;
        }

        services.AddInternalChatInfrastructure(configuration, hostEnvironment);
        var scanner = services.SingleOrDefault(descriptor => descriptor.ServiceType == typeof(IChatAttachmentScanner));
        Assert.Equal(expectedScanner, scanner?.ImplementationType?.Name);
    }

    [Fact]
    public async Task Attachments_require_clean_storage_objects_and_remain_private_to_active_members()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var storage = new RecordingFileStorage();
        var scanner = new FixedAttachmentScanner(ChatAttachmentScanDisposition.Clean);
        await using var services = CreateChatServices(database, TimeProvider.System, storage, scanner);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();

        var direct = await repository.CreateDirectAsync(Actor(alice), new ChatParticipant(bob.Id), TestContext.Current.CancellationToken);
        var replay = await repository.CreateDirectAsync(Actor(bob), new ChatParticipant(alice.Id), TestContext.Current.CancellationToken);
        Assert.True(direct.Succeeded);
        Assert.True(replay.Succeeded);
        Assert.Equal(direct.Value!.Id, replay.Value!.Id);

        await using var content = new MemoryStream("private attachment"u8.ToArray());
        var upload = await attachments.UploadAsync(
            Actor(alice), direct.Value.Id,
            new ChatAttachmentUpload(content, "private.txt", "text/plain", content.Length),
            TestContext.Current.CancellationToken);
        Assert.True(upload.Succeeded);
        Assert.Equal("Clean", upload.Value!.ScanState);
        Assert.Equal(1, storage.SaveCount);
        Assert.Equal(1, scanner.ScanCount);
        Assert.True(storage.OpenReadCount > 0);

        // Both gates independently block attaching: a PendingScan chat state, and a Pending storage status.
        const string pendingState = "PendingScan";
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE internal.chat_attachments SET scan_state = {pendingState} WHERE id = {upload.Value.AttachmentId}",
            TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();
        var pendingSend = await repository.SendAsync(
            Actor(alice), direct.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), null, [upload.Value.AttachmentId]),
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.DependencyUnavailable, pendingSend.Status);
        const string cleanState = "Clean";
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE internal.chat_attachments SET scan_state = {cleanState} WHERE id = {upload.Value.AttachmentId}",
            TestContext.Current.CancellationToken);

        const string pendingStatus = "Pending";
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE internal.stored_file_objects SET scan_status = {pendingStatus}, scanned_at = NULL WHERE id = {upload.Value.StoredFileObjectId}",
            TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();
        var staleScanSend = await repository.SendAsync(
            Actor(alice), direct.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), null, [upload.Value.AttachmentId]),
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.DependencyUnavailable, staleScanSend.Status);

        const string cleanStatus = "Clean";
        var rescannedAt = DateTimeOffset.UtcNow;
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE internal.stored_file_objects SET scan_status = {cleanStatus}, scanned_at = {rescannedAt} WHERE id = {upload.Value.StoredFileObjectId}",
            TestContext.Current.CancellationToken);
        var sent = await repository.SendAsync(
            Actor(alice), direct.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), null, [upload.Value.AttachmentId]),
            TestContext.Current.CancellationToken);
        Assert.True(sent.Succeeded);

        var deniedDownload = await attachments.DownloadAsync(Actor(ceo), direct.Value.Id, upload.Value.AttachmentId, TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.NotFound, deniedDownload.Status);

        var download = await attachments.DownloadAsync(Actor(bob), direct.Value.Id, upload.Value.AttachmentId, TestContext.Current.CancellationToken);
        Assert.True(download.Succeeded);
        using var reader = new StreamReader(download.Value!.Content);
        Assert.Equal("private attachment", await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Attachment_upload_rejects_spoofed_active_content_before_shared_storage_write()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var storage = new RecordingFileStorage();
        await using var services = CreateChatServices(database, TimeProvider.System, storage);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();
        var direct = await repository.CreateDirectAsync(
            Actor(alice),
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);
        Assert.True(direct.Succeeded);

        await using var content = new MemoryStream("<html><script>alert(1)</script></html>"u8.ToArray());
        var upload = await attachments.UploadAsync(
            Actor(alice),
            direct.Value!.Id,
            new ChatAttachmentUpload(content, "notes.txt", "text/plain", content.Length),
            TestContext.Current.CancellationToken);

        Assert.Equal(ChatOperationStatus.Validation, upload.Status);
        Assert.Equal("ASQ-CHAT-ATTACHMENT-CONTENT-MISMATCH", upload.ErrorCode);
        Assert.Equal(0, storage.SaveCount);
    }

    [Fact]
    public async Task Rejected_scanner_verdict_fails_the_upload_never_becomes_clean_and_removes_the_object()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var storage = new RecordingFileStorage();
        var scanner = new FixedAttachmentScanner(ChatAttachmentScanDisposition.SecurityRejected);
        await using var services = CreateChatServices(database, TimeProvider.System, storage, scanner);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();
        var direct = await repository.CreateDirectAsync(
            Actor(alice),
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);

        await using var content = new MemoryStream([1, 2, 3, 4]);
        var upload = await attachments.UploadAsync(
            Actor(alice),
            direct.Value!.Id,
            new ChatAttachmentUpload(content, "payload.bin", "application/octet-stream", content.Length),
            TestContext.Current.CancellationToken);

        Assert.False(upload.Succeeded);
        Assert.Equal(ChatOperationStatus.Validation, upload.Status);
        Assert.Equal("ASQ-CHAT-ATTACHMENT-REJECTED", upload.ErrorCode);
        var (attachmentId, storedFileId) = await SingleAttachmentAsync(database);
        Assert.Equal("SecurityRejected", await ScalarAsync(database, "SELECT scan_state AS \"Value\" FROM internal.chat_attachments WHERE id = {0}", attachmentId));
        Assert.Equal("Infected", await ScalarAsync(database, "SELECT scan_status AS \"Value\" FROM internal.stored_file_objects WHERE id = {0}", storedFileId));
        Assert.Equal(1, storage.DeleteCount);

        var send = await repository.SendAsync(
            Actor(alice),
            direct.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), null, [attachmentId]),
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.DependencyUnavailable, send.Status);
        var download = await attachments.DownloadAsync(
            Actor(alice), direct.Value.Id, attachmentId, TestContext.Current.CancellationToken);
        Assert.False(download.Succeeded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Scanner_failure_or_exception_fails_the_upload_closed_and_removes_the_file(bool scannerThrows)
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var storage = new RecordingFileStorage();
        IChatAttachmentScanner scanner = scannerThrows
            ? new ThrowingAttachmentScanner()
            : new FixedAttachmentScanner(ChatAttachmentScanDisposition.ScanFailed);
        await using var services = CreateChatServices(database, TimeProvider.System, storage, scanner);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();
        var direct = await repository.CreateDirectAsync(Actor(alice), new ChatParticipant(bob.Id), TestContext.Current.CancellationToken);

        await using var content = new MemoryStream("hello"u8.ToArray());
        var upload = await attachments.UploadAsync(
            Actor(alice), direct.Value!.Id,
            new ChatAttachmentUpload(content, "note.txt", "text/plain", content.Length),
            TestContext.Current.CancellationToken);

        Assert.False(upload.Succeeded);
        Assert.Equal(ChatOperationStatus.DependencyUnavailable, upload.Status);
        Assert.Equal("ASQ-CHAT-ATTACHMENT-SCAN-UNAVAILABLE", upload.ErrorCode);
        Assert.Equal(1, storage.DeleteCount);
        Assert.Equal("0", await ScalarAsync(database, "SELECT count(*)::text AS \"Value\" FROM internal.chat_attachments WHERE scan_state = 'Clean'"));
        Assert.Equal("0", await ScalarAsync(database, "SELECT count(*)::text AS \"Value\" FROM internal.stored_file_objects WHERE scan_status = 'Clean'"));
    }

    [Fact]
    public async Task Oversize_and_disallowed_type_uploads_are_rejected_before_storage_and_scanning()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var storage = new RecordingFileStorage();
        var scanner = new FixedAttachmentScanner(ChatAttachmentScanDisposition.Clean);
        await using var services = CreateChatServices(database, TimeProvider.System, storage, scanner);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();
        var direct = await repository.CreateDirectAsync(Actor(alice), new ChatParticipant(bob.Id), TestContext.Current.CancellationToken);

        await using var small = new MemoryStream("x"u8.ToArray());
        var oversize = await attachments.UploadAsync(
            Actor(alice), direct.Value!.Id,
            new ChatAttachmentUpload(small, "big.txt", "text/plain", 2 * 1024 * 1024),
            TestContext.Current.CancellationToken);
        Assert.Equal("ASQ-CHAT-ATTACHMENT-TOO-LARGE", oversize.ErrorCode);

        await using var exe = new MemoryStream("MZ"u8.ToArray());
        var disallowed = await attachments.UploadAsync(
            Actor(alice), direct.Value.Id,
            new ChatAttachmentUpload(exe, "run.exe", "application/x-msdownload", exe.Length),
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.Validation, disallowed.Status);

        Assert.Equal(0, storage.SaveCount);
        Assert.Equal(0, scanner.ScanCount);
    }

    [Fact]
    public async Task Reconciliation_makes_progress_when_many_deleted_rows_precede_new_abandoned_uploads()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var clock = new AdjustableTimeProvider(DateTimeOffset.Parse("2026-09-19T10:00:00Z"));
        var storage = new RecordingFileStorage();
        await using var services = CreateChatServices(
            database,
            clock,
            storage,
            settingsOverride: new Dictionary<string, string?> { ["Chat:Attachments:MaxReconciliationRowsPerCycle"] = "1" });
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();
        var reconciler = scope.ServiceProvider.GetRequiredService<IChatAttachmentReconciler>();
        var direct = await repository.CreateDirectAsync(Actor(alice), new ChatParticipant(bob.Id), TestContext.Current.CancellationToken);
        foreach (var name in new[] { "first.txt", "second.txt" })
        {
            await using var content = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(name));
            Assert.True((await attachments.UploadAsync(
                Actor(alice), direct.Value!.Id,
                new ChatAttachmentUpload(content, name, "text/plain", content.Length),
                TestContext.Current.CancellationToken)).Succeeded);
            clock.Advance(TimeSpan.FromSeconds(1));
        }

        clock.Advance(TimeSpan.FromHours(2));
        await reconciler.ReconcileAsync(TestContext.Current.CancellationToken);
        await reconciler.ReconcileAsync(TestContext.Current.CancellationToken);

        var keys = await database.Database.SqlQueryRaw<string>(
                "SELECT s.blob_key AS \"Value\" FROM internal.chat_attachments a JOIN internal.stored_file_objects s ON s.id = a.stored_file_object_id")
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, keys.Count);
        foreach (var key in keys)
        {
            Assert.False(await storage.ExistsAsync(key, TestContext.Current.CancellationToken), $"bytes for {key} were never removed");
        }
    }

    [Fact]
    public async Task Reconciliation_commits_deleted_state_before_removing_shared_storage_object()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var clock = new AdjustableTimeProvider(DateTimeOffset.Parse("2026-09-19T10:00:00Z"));
        var storage = new RecordingFileStorage();
        await using var services = CreateChatServices(database, clock, storage);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();
        var reconciler = scope.ServiceProvider.GetRequiredService<IChatAttachmentReconciler>();
        var direct = await repository.CreateDirectAsync(
            Actor(alice),
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);

        await using var content = new MemoryStream("abandoned"u8.ToArray());
        var upload = await attachments.UploadAsync(
            Actor(alice),
            direct.Value!.Id,
            new ChatAttachmentUpload(content, "abandoned.txt", "text/plain", content.Length),
            TestContext.Current.CancellationToken);
        Assert.True(upload.Succeeded);
        var attachmentId = upload.Value!.AttachmentId;
        var observedCommittedDelete = false;
        storage.BeforeDeleteAsync = async _ =>
        {
            var deletedAt = await database.Database.SqlQueryRaw<DateTimeOffset?>(
                    "SELECT deleted_at AS \"Value\" FROM internal.chat_attachments WHERE id = {0}",
                    attachmentId)
                .SingleAsync(TestContext.Current.CancellationToken);
            observedCommittedDelete = deletedAt is not null;
        };
        clock.Advance(TimeSpan.FromHours(2));

        var deleted = await reconciler.ReconcileAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, deleted);
        Assert.True(observedCommittedDelete);
    }

    [Fact]
    public async Task Realtime_audience_excludes_removed_members_and_supports_also_include()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var audience = scope.ServiceProvider.GetRequiredService<IChatRealtimeAudience>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Audience", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);

        var before = await audience.ListActiveUserIdsAsync(group.Value!.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(ChatUserIdentity.FromEmployeeId(alice.Id), before);
        Assert.Contains(ChatUserIdentity.FromEmployeeId(bob.Id), before);
        Assert.Contains(ChatUserIdentity.FromEmployeeId(ceo.Id), before);

        var removed = await repository.RemoveMemberAsync(
            Actor(alice),
            group.Value.Id,
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);
        Assert.True(removed.Succeeded);

        var after = await audience.ListActiveUserIdsAsync(group.Value.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(ChatUserIdentity.FromEmployeeId(alice.Id), after);
        Assert.DoesNotContain(ChatUserIdentity.FromEmployeeId(bob.Id), after);

        var withAlsoInclude = await audience.ListActiveUserIdsAsync(
            group.Value.Id,
            alsoIncludeEmployeeId: bob.Id,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(ChatUserIdentity.FromEmployeeId(bob.Id), withAlsoInclude);
        Assert.Contains(ChatUserIdentity.FromEmployeeId(alice.Id), withAlsoInclude);
    }

    [Fact]
    public async Task Realtime_and_catch_up_respect_join_visibility_and_removal()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var publisher = new RecordingChatEventPublisher();
        await using var services = CreateChatServices(
            database,
            TimeProvider.System,
            eventPublisher: publisher);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var audience = scope.ServiceProvider.GetRequiredService<IChatRealtimeAudience>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Recovery", [new ChatParticipant(bob.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);

        var beforeJoin = await repository.SendAsync(
            Actor(alice),
            group.Value!.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "before join", []),
            TestContext.Current.CancellationToken);
        Assert.True(beforeJoin.Succeeded);

        var added = await repository.AddMemberAsync(
            Actor(alice),
            group.Value.Id,
            new AddChatMemberCommand(new ChatParticipant(ceo.Id)),
            TestContext.Current.CancellationToken);
        Assert.True(added.Succeeded);

        var beforeAudience = await audience.ListActiveUserIdsAsync(
            group.Value.Id,
            messageSequence: beforeJoin.Value!.Sequence,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.DoesNotContain(ChatUserIdentity.FromEmployeeId(ceo.Id), beforeAudience);

        var hiddenRead = await repository.MarkReadAsync(
            Actor(bob),
            group.Value.Id,
            new MarkChatReadCommand(beforeJoin.Value.Sequence),
            TestContext.Current.CancellationToken);
        Assert.True(hiddenRead.Succeeded);

        var afterJoin = await repository.SendAsync(
            Actor(alice),
            group.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "after join", []),
            TestContext.Current.CancellationToken);
        Assert.True(afterJoin.Succeeded);

        var markedRead = await repository.MarkReadAsync(
            Actor(bob),
            group.Value.Id,
            new MarkChatReadCommand(afterJoin.Value!.Sequence),
            TestContext.Current.CancellationToken);
        Assert.True(markedRead.Succeeded);

        var recovered = await repository.ListEventsAsync(
            Actor(ceo),
            group.Value.Id,
            0,
            100,
            TestContext.Current.CancellationToken);
        Assert.True(recovered.Succeeded);
        Assert.DoesNotContain(
            recovered.Value!.Events,
            chatEvent => chatEvent.EventType == "message.created"
                && chatEvent.Sequence == beforeJoin.Value.Sequence);
        Assert.Contains(
            recovered.Value.Events,
            chatEvent => chatEvent.EventType == "conversation.membershipChanged");
        Assert.Contains(
            recovered.Value.Events,
            chatEvent => chatEvent.EventType == "message.created"
                && chatEvent.Message?.Body == "after join");
        Assert.Contains(
            recovered.Value.Events,
            chatEvent => chatEvent.EventType == "read.updated"
                && chatEvent.ActorEmployeeId == bob.Id
                && chatEvent.Sequence == afterJoin.Value.Sequence);
        Assert.DoesNotContain(
            recovered.Value.Events,
            chatEvent => chatEvent.EventType == "read.updated"
                && chatEvent.ActorEmployeeId == bob.Id
                && chatEvent.Sequence == beforeJoin.Value.Sequence);
        Assert.True(recovered.Value.NextPosition > 0);

        var noMore = await repository.ListEventsAsync(
            Actor(ceo),
            group.Value.Id,
            recovered.Value.NextPosition,
            100,
            TestContext.Current.CancellationToken);
        Assert.True(noMore.Succeeded);
        Assert.Empty(noMore.Value!.Events);
        Assert.Equal(recovered.Value.NextPosition, noMore.Value.NextPosition);

        var removed = await repository.RemoveMemberAsync(
            Actor(alice),
            group.Value.Id,
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);
        Assert.True(removed.Succeeded);
        Assert.Equal(
            bob.Id,
            Assert.Single(
                publisher.Events,
                chatEvent =>
                    chatEvent.EventType == "conversation.membershipChanged"
                    && chatEvent.AlsoIncludeEmployeeId == bob.Id)
                .AlsoIncludeEmployeeId);

        var afterRemoval = await repository.SendAsync(
            Actor(alice),
            group.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "after removal", []),
            TestContext.Current.CancellationToken);
        Assert.True(afterRemoval.Succeeded);

        var removedCatchUp = await repository.ListEventsAsync(
            Actor(bob),
            group.Value.Id,
            0,
            100,
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.NotFound, removedCatchUp.Status);
    }

    [Fact]
    public async Task Direct_message_creates_pending_notification_outbox_row_for_recipient()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(database, TimeProvider.System, notificationWriter: writer);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var direct = await repository.CreateDirectAsync(
            Actor(alice),
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);
        Assert.True(direct.Succeeded);

        var sent = await repository.SendAsync(
            Actor(alice),
            direct.Value!.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "Hello Bob", []),
            TestContext.Current.CancellationToken);
        Assert.True(sent.Succeeded);

        var call = Assert.Single(writer.Calls);
        Assert.Equal("ChatDirectMessage", call.NotificationType);
        Assert.Equal(bob.WorkEmail, call.RecipientEmail);
        Assert.Equal("ChatMessage", call.AggregateType);
    }

    [Fact]
    public async Task Group_message_does_not_create_notification_outbox_row()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(database, TimeProvider.System, notificationWriter: writer);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Phase 5 group", [new ChatParticipant(bob.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);

        var sent = await repository.SendAsync(
            Actor(alice),
            group.Value!.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "Group message", []),
            TestContext.Current.CancellationToken);
        Assert.True(sent.Succeeded);

        Assert.Empty(writer.Calls);
    }

    [Fact]
    public async Task Idempotent_message_replay_does_not_duplicate_notification()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(database, TimeProvider.System, notificationWriter: writer);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var direct = await repository.CreateDirectAsync(
            Actor(alice),
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);
        Assert.True(direct.Succeeded);

        var clientId = Guid.NewGuid();
        var first = await repository.SendAsync(
            Actor(alice),
            direct.Value!.Id,
            new SendChatMessageCommand(clientId, "Original", []),
            TestContext.Current.CancellationToken);
        Assert.True(first.Succeeded);

        var replay = await repository.SendAsync(
            Actor(alice),
            direct.Value.Id,
            new SendChatMessageCommand(clientId, "Replay", []),
            TestContext.Current.CancellationToken);
        Assert.True(replay.Succeeded);
        Assert.Equal(first.Value!.Id, replay.Value!.Id);

        Assert.Single(writer.Calls);
    }

    [Fact]
    public async Task Add_member_creates_pending_notification_for_new_member()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(database, TimeProvider.System, notificationWriter: writer);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Notify on join", [new ChatParticipant(bob.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);
        writer.Calls.Clear();

        var added = await repository.AddMemberAsync(
            Actor(alice),
            group.Value!.Id,
            new AddChatMemberCommand(new ChatParticipant(ceo.Id)),
            TestContext.Current.CancellationToken);
        Assert.True(added.Succeeded);

        var call = Assert.Single(writer.Calls);
        Assert.Equal("ChatMemberAdded", call.NotificationType);
        Assert.Equal(ceo.WorkEmail, call.RecipientEmail);
        Assert.Equal("ChatMembership", call.AggregateType);
    }

    [Fact]
    public async Task Remove_member_creates_pending_notification_for_removed_member()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(database, TimeProvider.System, notificationWriter: writer);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Notify on remove", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);
        writer.Calls.Clear();

        var removed = await repository.RemoveMemberAsync(
            Actor(alice),
            group.Value!.Id,
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);
        Assert.True(removed.Succeeded);

        var call = Assert.Single(writer.Calls);
        Assert.Equal("ChatMemberRemoved", call.NotificationType);
        Assert.Equal(bob.WorkEmail, call.RecipientEmail);
        Assert.Equal("ChatMembership", call.AggregateType);
    }

    [Fact]
    public async Task Chat_queues_no_email_unless_email_notifications_are_enabled()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(
            database,
            TimeProvider.System,
            notificationWriter: writer,
            settingsOverride: new Dictionary<string, string?> { ["Chat:Notifications:EmailEnabled"] = "false" });
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var ct = TestContext.Current.CancellationToken;

        var direct = await repository.CreateDirectAsync(Actor(alice), new ChatParticipant(bob.Id), ct);
        Assert.True((await repository.SendAsync(Actor(alice), direct.Value!.Id, new SendChatMessageCommand(Guid.NewGuid(), "hi", []), ct)).Succeeded);
        var group = await repository.CreateGroupAsync(
            Actor(alice), new CreateGroupConversationCommand("Quiet", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]), ct);
        Assert.True((await repository.RemoveMemberAsync(Actor(alice), group.Value!.Id, new ChatParticipant(bob.Id), ct)).Succeeded);

        Assert.Empty(writer.Calls);
    }

    [Fact]
    public async Task Removed_member_receives_no_notification_for_subsequent_group_messages()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(database, TimeProvider.System, notificationWriter: writer);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Post-removal silence", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);

        var removed = await repository.RemoveMemberAsync(
            Actor(alice),
            group.Value!.Id,
            new ChatParticipant(bob.Id),
            TestContext.Current.CancellationToken);
        Assert.True(removed.Succeeded);
        writer.Calls.Clear();

        var sent = await repository.SendAsync(
            Actor(alice),
            group.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "After removal", []),
            TestContext.Current.CancellationToken);
        Assert.True(sent.Succeeded);

        Assert.Empty(writer.Calls);
    }

    [Theory]
    [InlineData("archive", "40001")]
    [InlineData("archive", "40P01")]
    [InlineData("unarchive", "40001")]
    [InlineData("createDirect", "40001")]
    [InlineData("createDirect", "40P01")]
    [InlineData("createGroup", "40001")]
    [InlineData("createGroup", "40P01")]
    [InlineData("send", "40001")]
    [InlineData("send", "40P01")]
    [InlineData("addMember", "40001")]
    [InlineData("addMember", "40P01")]
    [InlineData("changeRole", "40001")]
    [InlineData("changeRole", "40P01")]
    [InlineData("removeMember", "40001")]
    [InlineData("removeMember", "40P01")]
    [InlineData("leave", "40001")]
    [InlineData("leave", "40P01")]
    [InlineData("transfer", "40001")]
    [InlineData("transfer", "40P01")]
    [InlineData("edit", "40001")]
    [InlineData("edit", "40P01")]
    [InlineData("delete", "40001")]
    [InlineData("delete", "40P01")]
    [InlineData("read", "40001")]
    [InlineData("read", "40P01")]
    public async Task Serialization_and_deadlock_failures_map_to_a_retry_conflict_for_every_mutating_operation(
        string operation,
        string sqlState)
    {
        var fault = new FaultInjectingInterceptor();
        await using var database = _testDatabase.CreateDbContext(fault);
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var dave = NewEmployee("Dave", DateTimeOffset.UtcNow);
        database.Employees.Add(dave);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var ct = TestContext.Current.CancellationToken;

        var group = await repo.CreateGroupAsync(
            Actor(alice), new CreateGroupConversationCommand("Faults", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]), ct);
        Assert.True(group.Succeeded);
        var groupId = group.Value!.Id;
        var message = await repo.SendAsync(
            Actor(alice), groupId, new SendChatMessageCommand(Guid.NewGuid(), "seed", []), ct);
        Assert.True(message.Succeeded);
        if (operation == "unarchive")
        {
            Assert.True((await repo.ArchiveAsync(Actor(bob), groupId, ct)).Succeeded);
        }

        database.ChangeTracker.Clear();
        fault.SqlState = sqlState;
        ChatOperationResult<bool>? boolResult = null;
        ChatOperationResult<ChatConversationDto>? conversationResult = null;
        ChatOperationResult<ChatMessageDto>? messageResult = null;
        switch (operation)
        {
            case "archive": boolResult = await repo.ArchiveAsync(Actor(bob), groupId, ct); break;
            case "unarchive": boolResult = await repo.UnarchiveAsync(Actor(bob), groupId, ct); break;
            case "createDirect": conversationResult = await repo.CreateDirectAsync(Actor(bob), new ChatParticipant(ceo.Id), ct); break;
            case "createGroup": conversationResult = await repo.CreateGroupAsync(Actor(alice), new CreateGroupConversationCommand("Other", [new ChatParticipant(bob.Id)]), ct); break;
            case "send": messageResult = await repo.SendAsync(Actor(alice), groupId, new SendChatMessageCommand(Guid.NewGuid(), "again", []), ct); break;
            case "addMember": boolResult = await repo.AddMemberAsync(Actor(alice), groupId, new AddChatMemberCommand(new ChatParticipant(dave.Id)), ct); break;
            case "changeRole": boolResult = await repo.ChangeMemberRoleAsync(Actor(alice), groupId, new ChatParticipant(bob.Id), new ChangeChatMemberRoleCommand(ChatMembershipRole.Administrator), ct); break;
            case "removeMember": boolResult = await repo.RemoveMemberAsync(Actor(alice), groupId, new ChatParticipant(bob.Id), ct); break;
            case "leave": boolResult = await repo.LeaveAsync(Actor(bob), groupId, ct); break;
            case "transfer": boolResult = await repo.TransferOwnershipAsync(Actor(alice), groupId, new TransferChatOwnershipCommand(new ChatParticipant(bob.Id)), ct); break;
            case "edit": messageResult = await repo.EditAsync(Actor(alice), groupId, message.Value!.Id, new EditChatMessageCommand("edited", message.Value.RowVersion), ct); break;
            case "delete": boolResult = await repo.DeleteAsync(Actor(alice), groupId, message.Value!.Id, message.Value.RowVersion, ct); break;
            case "read": boolResult = await repo.MarkReadAsync(Actor(bob), groupId, new MarkChatReadCommand(message.Value!.Sequence), ct); break;
            default: throw new ArgumentOutOfRangeException(nameof(operation), operation, null);
        }

        fault.SqlState = null;
        var failed = boolResult is not null
            ? (boolResult.Succeeded, boolResult.Status, boolResult.ErrorCode)
            : conversationResult is not null
                ? (conversationResult.Succeeded, conversationResult.Status, conversationResult.ErrorCode)
                : (messageResult!.Succeeded, messageResult.Status, messageResult.ErrorCode);
        Assert.False(failed.Succeeded);
        Assert.Equal(ChatOperationStatus.Conflict, failed.Status);
        Assert.Equal("ASQ-CHAT-RETRY", failed.ErrorCode);
    }

    [Fact]
    public async Task Group_creation_requires_at_least_one_other_member()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, _, _) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var solo = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Solo", []),
            TestContext.Current.CancellationToken);

        Assert.False(solo.Succeeded);
        Assert.Equal(ChatOperationStatus.Validation, solo.Status);
        Assert.Equal("ASQ-CHAT-GROUP-MINIMUM-MEMBERS", solo.ErrorCode);
        var listed = await repository.ListForMemberAsync(Actor(alice), true, TestContext.Current.CancellationToken);
        Assert.Empty(listed.Value!);
    }

    [Fact]
    public async Task Removing_the_last_non_owner_from_a_group_is_rejected()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Pair", [new ChatParticipant(bob.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);

        var removed = await repository.RemoveMemberAsync(
            Actor(alice), group.Value!.Id, new ChatParticipant(bob.Id), TestContext.Current.CancellationToken);

        Assert.Equal(ChatOperationStatus.Conflict, removed.Status);
        Assert.Equal("ASQ-CHAT-GROUP-MINIMUM-MEMBERS", removed.ErrorCode);
        var bobView = await repository.ListForMemberAsync(Actor(bob), false, TestContext.Current.CancellationToken);
        Assert.Single(bobView.Value!, conversation => conversation.Id == group.Value.Id);
    }

    [Fact]
    public async Task Member_can_leave_a_group_and_loses_access_immediately()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var publisher = new RecordingChatEventPublisher();
        await using var services = CreateChatServices(database, TimeProvider.System, eventPublisher: publisher);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Leavers", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);
        var conversationId = group.Value!.Id;

        var left = await repository.LeaveAsync(Actor(bob), conversationId, TestContext.Current.CancellationToken);
        Assert.True(left.Succeeded);

        Assert.Equal(
            bob.Id,
            Assert.Single(
                publisher.Events,
                chatEvent => chatEvent.EventType == "conversation.membershipChanged"
                    && chatEvent.AlsoIncludeEmployeeId == bob.Id)
                .AlsoIncludeEmployeeId);
        var bobView = await repository.ListForMemberAsync(Actor(bob), true, TestContext.Current.CancellationToken);
        Assert.Empty(bobView.Value!);
        var bobSend = await repository.SendAsync(
            Actor(bob), conversationId, new SendChatMessageCommand(Guid.NewGuid(), "still here?", []), TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.NotFound, bobSend.Status);
        var leaveAgain = await repository.LeaveAsync(Actor(bob), conversationId, TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.NotFound, leaveAgain.Status);

        var aliceView = await repository.ListForMemberAsync(Actor(alice), false, TestContext.Current.CancellationToken);
        var remaining = Assert.Single(aliceView.Value!, conversation => conversation.Id == conversationId);
        Assert.DoesNotContain(remaining.Participants, participant => participant.EmployeeId == bob.Id);
        Assert.Equal(2, remaining.Participants.Count);
    }

    [Fact]
    public async Task Leave_is_rejected_for_owner_direct_conversation_and_minimum_size_group()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var pair = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Pair", [new ChatParticipant(bob.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(pair.Succeeded);
        var direct = await repository.CreateDirectAsync(
            Actor(alice), new ChatParticipant(bob.Id), TestContext.Current.CancellationToken);
        Assert.True(direct.Succeeded);

        var ownerLeave = await repository.LeaveAsync(Actor(alice), pair.Value!.Id, TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.Conflict, ownerLeave.Status);
        Assert.Equal("ASQ-CHAT-OWNER-TRANSFER-REQUIRED", ownerLeave.ErrorCode);

        var minimumLeave = await repository.LeaveAsync(Actor(bob), pair.Value.Id, TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.Conflict, minimumLeave.Status);
        Assert.Equal("ASQ-CHAT-GROUP-MINIMUM-MEMBERS", minimumLeave.ErrorCode);

        var directLeave = await repository.LeaveAsync(Actor(bob), direct.Value!.Id, TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.Conflict, directLeave.Status);
        Assert.Equal("ASQ-CHAT-DIRECT-IMMUTABLE", directLeave.ErrorCode);

        var unknown = await repository.LeaveAsync(Actor(bob), Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.NotFound, unknown.Status);
    }

    [Fact]
    public async Task Member_who_left_can_be_readded_and_only_sees_messages_from_rejoin()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Rejoin", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]),
            TestContext.Current.CancellationToken);
        Assert.True(group.Succeeded);
        var conversationId = group.Value!.Id;

        Assert.True((await repository.SendAsync(
            Actor(alice), conversationId, new SendChatMessageCommand(Guid.NewGuid(), "before leave", []),
            TestContext.Current.CancellationToken)).Succeeded);
        Assert.True((await repository.LeaveAsync(
            Actor(bob), conversationId, TestContext.Current.CancellationToken)).Succeeded);
        Assert.True((await repository.SendAsync(
            Actor(alice), conversationId, new SendChatMessageCommand(Guid.NewGuid(), "while away", []),
            TestContext.Current.CancellationToken)).Succeeded);
        Assert.True((await repository.AddMemberAsync(
            Actor(alice), conversationId, new AddChatMemberCommand(new ChatParticipant(bob.Id)),
            TestContext.Current.CancellationToken)).Succeeded);
        Assert.True((await repository.SendAsync(
            Actor(alice), conversationId, new SendChatMessageCommand(Guid.NewGuid(), "after rejoin", []),
            TestContext.Current.CancellationToken)).Succeeded);

        var visible = await repository.ListMessagesAsync(
            Actor(bob), conversationId, null, 50, TestContext.Current.CancellationToken);
        Assert.True(visible.Succeeded);
        Assert.Equal("after rejoin", Assert.Single(visible.Value!).Body);

        var rows = await database.Database.SqlQueryRaw<long>(
                "SELECT count(*)::bigint AS \"Value\" FROM internal.chat_conversation_members WHERE conversation_id = {0} AND employee_id = {1}",
                conversationId,
                bob.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
        var activeRows = await database.Database.SqlQueryRaw<long>(
                "SELECT count(*)::bigint AS \"Value\" FROM internal.chat_conversation_members WHERE conversation_id = {0} AND employee_id = {1} AND left_at IS NULL",
                conversationId,
                bob.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2L, rows);
        Assert.Equal(1L, activeRows);
    }

    [Fact]
    public async Task Concurrent_leaves_cannot_shrink_a_group_below_the_minimum()
    {
        Guid conversationId;
        Employee alice;
        Employee bob;
        Employee ceo;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            (alice, bob, ceo) = await SeedEmployeesAsync(setup);
            await using var setupServices = CreateChatServices(setup, TimeProvider.System);
            using var setupScope = setupServices.CreateScope();
            var setupRepository = setupScope.ServiceProvider.GetRequiredService<IChatRepository>();
            var group = await setupRepository.CreateGroupAsync(
                Actor(alice),
                new CreateGroupConversationCommand("Concurrent leave", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]),
                TestContext.Current.CancellationToken);
            Assert.True(group.Succeeded);
            conversationId = group.Value!.Id;
        }

        await using var firstDatabase = _testDatabase.CreateDbContext();
        await using var secondDatabase = _testDatabase.CreateDbContext();
        await using var firstServices = CreateChatServices(firstDatabase, TimeProvider.System);
        await using var secondServices = CreateChatServices(secondDatabase, TimeProvider.System);
        using var firstScope = firstServices.CreateScope();
        using var secondScope = secondServices.CreateScope();
        var results = await Task.WhenAll(
            firstScope.ServiceProvider.GetRequiredService<IChatRepository>().LeaveAsync(
                Actor(bob), conversationId, TestContext.Current.CancellationToken),
            secondScope.ServiceProvider.GetRequiredService<IChatRepository>().LeaveAsync(
                Actor(ceo), conversationId, TestContext.Current.CancellationToken));

        Assert.Single(results, result => result.Succeeded);
        Assert.Single(results, result => result.Status == ChatOperationStatus.Conflict);
        await using var verification = _testDatabase.CreateDbContext();
        var active = await verification.Set<ChatConversationMemberEntity>().CountAsync(
            member => member.ConversationId == conversationId && member.LeftAt == null,
            TestContext.Current.CancellationToken);
        Assert.Equal(2, active);
    }

    private static ServiceProvider CreateChatServices(
        InternalSystemDbContext database,
        TimeProvider timeProvider,
        IFileStorage? fileStorage = null,
        IChatAttachmentScanner? scanner = null,
        IChatEventPublisher? eventPublisher = null,
        INotificationOutboxWriter? notificationWriter = null,
        IReadOnlyDictionary<string, string?>? settingsOverride = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Chat:Persistence:Enabled"] = "true",
            ["Chat:Notifications:EmailEnabled"] = "true",
            ["Chat:Attachments:MaxBytes"] = "1048576",
            ["Chat:Attachments:StagedFileMaxAgeSeconds"] = "3600",
            ["Chat:Attachments:ReconciliationIntervalSeconds"] = "300",
            ["Chat:Attachments:MaxReconciliationRowsPerCycle"] = "100",
        };
        foreach (var overridden in settingsOverride ?? new Dictionary<string, string?>())
        {
            settings[overridden.Key] = overridden.Value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(timeProvider);
        services.AddSingleton(fileStorage ?? new RecordingFileStorage());
        services.AddSingleton(scanner ?? new FixedAttachmentScanner(ChatAttachmentScanDisposition.Clean));
        if (eventPublisher is not null)
        {
            services.AddSingleton(eventPublisher);
        }
        if (notificationWriter is not null)
        {
            services.AddSingleton(notificationWriter);
        }
        services.AddSingleton<IInternalSystemDbSession>(database);
        services.AddScoped<IStoredFileObjectLifecycle, StoredFileObjectLifecycle>();
        services.AddInternalChatInfrastructure(configuration);
        return services.BuildServiceProvider(validateScopes: true);
    }

    private static async Task<(Employee Alice, Employee Bob, Employee Ceo)> SeedEmployeesAsync(InternalSystemDbContext database)
    {
        var now = DateTimeOffset.UtcNow;
        var alice = NewEmployee("Alice", now);
        var bob = NewEmployee("Bob", now);
        var ceo = NewEmployee("Chief Executive", now);
        database.Employees.AddRange(alice, bob, ceo);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (alice, bob, ceo);
    }

    private static Employee NewEmployee(string name, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeNumber = Guid.NewGuid().ToString("N"),
        DisplayName = name,
        WorkEmail = $"{Guid.NewGuid():N}@example.test",
        EmploymentStatus = EmploymentStatus.Active,
        HiredAt = now,
        ActivatedAt = now,
        CreatedAt = now,
        UpdatedAt = now,
    };

    private static ChatActor Actor(Employee employee) => new(employee.Id, employee.DisplayName);

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;

        public string ApplicationName { get; set; } = "chat-tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private sealed class ThrowingAttachmentScanner : IChatAttachmentScanner
    {
        public Task<ChatAttachmentScanDisposition> ScanAsync(
            Stream content,
            string fileName,
            string contentType,
            CancellationToken cancellationToken = default) =>
            throw new IOException("scanner unavailable");
    }

    private static async Task<(Guid AttachmentId, Guid StoredFileId)> SingleAttachmentAsync(InternalSystemDbContext database)
    {
        var attachmentId = Guid.Parse(await ScalarAsync(database, "SELECT id::text AS \"Value\" FROM internal.chat_attachments"));
        var storedFileId = Guid.Parse(await ScalarAsync(database, "SELECT stored_file_object_id::text AS \"Value\" FROM internal.chat_attachments WHERE id = {0}", attachmentId));
        return (attachmentId, storedFileId);
    }

    private static Task<string> ScalarAsync(InternalSystemDbContext database, string sql, params object[] parameters) =>
        database.Database.SqlQueryRaw<string>(sql, parameters).SingleAsync(TestContext.Current.CancellationToken);

    private sealed class FixedAttachmentScanner(ChatAttachmentScanDisposition disposition)
        : IChatAttachmentScanner
    {
        public int ScanCount { get; private set; }

        public Task<ChatAttachmentScanDisposition> ScanAsync(
            Stream content,
            string fileName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            _ = (content, fileName, contentType, cancellationToken);
            ScanCount++;
            return Task.FromResult(disposition);
        }
    }

    private sealed class RecordingChatEventPublisher : IChatEventPublisher
    {
        public List<ChatRealtimeEvent> Events { get; } = [];

        public ValueTask PublishAsync(
            ChatRealtimeEvent realtimeEvent,
            CancellationToken cancellationToken = default)
        {
            Events.Add(realtimeEvent);
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Throws a PostgreSQL error with the given SQLSTATE on the next writing command while armed.</summary>
    private sealed class FaultInjectingInterceptor : DbCommandInterceptor
    {
        public string? SqlState { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            ThrowIfArmed(command);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            ThrowIfArmed(command);
            return ValueTask.FromResult(result);
        }

        private void ThrowIfArmed(DbCommand command)
        {
            if (SqlState is null)
            {
                return;
            }

            var text = command.CommandText.TrimStart();
            if (text.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase)
                || text.StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
                || text.StartsWith("DELETE", StringComparison.OrdinalIgnoreCase))
            {
                throw new Npgsql.PostgresException("injected", "ERROR", "ERROR", SqlState);
            }
        }
    }

    private sealed class CountingCommandInterceptor : DbCommandInterceptor
    {
        public int ReaderCount { get; private set; }

        public void Reset() => ReaderCount = 0;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            ReaderCount++;
            return ValueTask.FromResult(result);
        }
    }

    private sealed class RecordingFileStorage : IFileStorage
    {
        private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);

        public int SaveCount { get; private set; }
        public int OpenReadCount { get; private set; }
        public int DeleteCount { get; private set; }
        public Func<string, Task>? BeforeDeleteAsync { get; set; }

        public async Task<StoredFile> SaveAsync(
            Stream content,
            string fileName,
            string? relativeDirectory = null,
            CancellationToken cancellationToken = default)
        {
            using var destination = new MemoryStream();
            await content.CopyToAsync(destination, cancellationToken);
            var id = Guid.NewGuid();
            var storedName = id.ToString("N") + Path.GetExtension(fileName);
            var key = string.IsNullOrWhiteSpace(relativeDirectory)
                ? storedName
                : $"{relativeDirectory}/{storedName}";
            _files[key] = destination.ToArray();
            SaveCount++;
            return new StoredFile
            {
                Id = id,
                OriginalFileName = fileName,
                StoredFileName = storedName,
                RelativePath = key,
                Size = destination.Length,
                ContentType = null,
                CreatedAt = DateTimeOffset.UtcNow,
            };
        }

        public Task<StoredFolder> SaveFolderAsync(
            string sourceDirectory,
            string? relativeDirectory = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Stream> OpenReadAsync(
            string relativePath,
            CancellationToken cancellationToken = default)
        {
            if (!_files.TryGetValue(relativePath, out var content))
            {
                throw new FileNotFoundException("Missing test object.", relativePath);
            }

            OpenReadCount++;
            return Task.FromResult<Stream>(new MemoryStream(content, writable: false));
        }

        public Task<bool> ExistsAsync(
            string relativePath,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_files.ContainsKey(relativePath));

        public async Task DeleteAsync(
            string relativePath,
            CancellationToken cancellationToken = default)
        {
            if (BeforeDeleteAsync is not null)
            {
                await BeforeDeleteAsync(relativePath);
            }

            if (!_files.Remove(relativePath))
            {
                throw new FileNotFoundException("Missing test object.", relativePath);
            }

            DeleteCount++;
        }
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset current) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => current;

        public void Advance(TimeSpan amount) => current = current.Add(amount);
    }

    private sealed class RecordingNotificationOutboxWriter : INotificationOutboxWriter
    {
        public List<(string NotificationType, string RecipientEmail, string AggregateType, Guid AggregateId)> Calls { get; } = [];

        public void Enqueue(
            string notificationType,
            string recipientEmail,
            string aggregateType,
            Guid aggregateId,
            string payloadJson,
            DateTimeOffset now)
        {
            Calls.Add((notificationType, recipientEmail, aggregateType, aggregateId));
        }
    }
}
