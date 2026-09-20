using System.Data.Common;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Infrastructure;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.FileStorage;
using A.Square.InternalSystem.FileStorage.Persistence.Configuration;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using A.Square.InternalSystem.Website.Submissions.Domain;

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
        var scanWorker = services.GetServices<IHostedService>()
            .OfType<ChatAttachmentScanHostedService>()
            .Single();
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
        await scanWorker.ProcessBatchAsync(TestContext.Current.CancellationToken);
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
    public async Task Stale_archive_returns_conversation_conflict()
    {
        Guid conversationId;
        Employee alice;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var seeded = await SeedEmployeesAsync(setup);
            alice = seeded.Alice;
            await using var setupServices = CreateChatServices(setup, TimeProvider.System);
            using var setupScope = setupServices.CreateScope();
            var direct = await setupScope.ServiceProvider.GetRequiredService<IChatRepository>()
                .CreateDirectAsync(
                    Actor(alice),
                    new ChatParticipant(seeded.Bob.Id),
                    TestContext.Current.CancellationToken);
            Assert.True(direct.Succeeded);
            conversationId = direct.Value!.Id;
        }

        await using var firstDatabase = _testDatabase.CreateDbContext();
        await using var staleDatabase = _testDatabase.CreateDbContext();
        _ = await firstDatabase.Set<ChatConversationEntity>().Include(conversation => conversation.Members)
            .SingleAsync(conversation => conversation.Id == conversationId, TestContext.Current.CancellationToken);
        _ = await staleDatabase.Set<ChatConversationEntity>().Include(conversation => conversation.Members)
            .SingleAsync(conversation => conversation.Id == conversationId, TestContext.Current.CancellationToken);
        await using var firstServices = CreateChatServices(firstDatabase, TimeProvider.System);
        await using var staleServices = CreateChatServices(staleDatabase, TimeProvider.System);
        using var firstScope = firstServices.CreateScope();
        using var staleScope = staleServices.CreateScope();

        var first = await firstScope.ServiceProvider.GetRequiredService<IChatRepository>()
            .ArchiveAsync(Actor(alice), conversationId, TestContext.Current.CancellationToken);
        var stale = await staleScope.ServiceProvider.GetRequiredService<IChatRepository>()
            .ArchiveAsync(Actor(alice), conversationId, TestContext.Current.CancellationToken);

        Assert.True(first.Succeeded);
        Assert.Equal(ChatOperationStatus.Conflict, stale.Status);
        Assert.Equal("ASQ-CHAT-STALE-CONVERSATION", stale.ErrorCode);
    }

    [Fact]
    public void Chat_attachments_fail_fast_outside_development_without_a_scanner_adapter()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Chat:Persistence:Enabled"] = "true",
                ["Chat:Attachments:MaxBytes"] = "1048576",
            })
            .Build();
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddInternalChatInfrastructure(configuration));

        Assert.Contains("IChatAttachmentScanner", exception.Message, StringComparison.Ordinal);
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
        var scanWorker = services.GetServices<IHostedService>()
            .OfType<ChatAttachmentScanHostedService>()
            .Single();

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
        Assert.Equal("PendingScan", upload.Value!.ScanState);
        Assert.Equal(1, storage.SaveCount);

        var pendingSend = await repository.SendAsync(
            Actor(alice), direct.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), null, [upload.Value.AttachmentId]),
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.DependencyUnavailable, pendingSend.Status);

        await scanWorker.ProcessBatchAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, scanner.ScanCount);
        Assert.True(storage.OpenReadCount > 0);

        const string pendingStatus = "Pending";
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE internal.stored_file_objects SET scan_status = {pendingStatus} WHERE id = {upload.Value.StoredFileObjectId}",
            TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();
        var staleScanSend = await repository.SendAsync(
            Actor(alice), direct.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), null, [upload.Value.AttachmentId]),
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.DependencyUnavailable, staleScanSend.Status);

        const string cleanStatus = "Clean";
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE internal.stored_file_objects SET scan_status = {cleanStatus} WHERE id = {upload.Value.StoredFileObjectId}",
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
    public async Task Rejected_scanner_verdict_never_becomes_clean_and_removes_shared_storage_object()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var storage = new RecordingFileStorage();
        var scanner = new FixedAttachmentScanner(ChatAttachmentScanDisposition.SecurityRejected);
        await using var services = CreateChatServices(database, TimeProvider.System, storage, scanner);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();
        var scanWorker = services.GetServices<IHostedService>()
            .OfType<ChatAttachmentScanHostedService>()
            .Single();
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
        Assert.True(upload.Succeeded);

        await scanWorker.ProcessBatchAsync(TestContext.Current.CancellationToken);

        var chatState = await database.Database.SqlQueryRaw<string>(
                "SELECT scan_state AS \"Value\" FROM internal.chat_attachments WHERE id = {0}",
                upload.Value!.AttachmentId)
            .SingleAsync(TestContext.Current.CancellationToken);
        var storageState = await database.Database.SqlQueryRaw<string>(
                "SELECT scan_status AS \"Value\" FROM internal.stored_file_objects WHERE id = {0}",
                upload.Value.StoredFileObjectId)
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("SecurityRejected", chatState);
        Assert.Equal("Infected", storageState);
        Assert.Equal(1, storage.DeleteCount);

        var send = await repository.SendAsync(
            Actor(alice),
            direct.Value.Id,
            new SendChatMessageCommand(Guid.NewGuid(), null, [upload.Value.AttachmentId]),
            TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.DependencyUnavailable, send.Status);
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
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(database, TimeProvider.System, notificationWriter: writer);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Notify on remove", [new ChatParticipant(bob.Id)]),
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
    public async Task Removed_member_receives_no_notification_for_subsequent_group_messages()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(database, TimeProvider.System, notificationWriter: writer);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var group = await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Post-removal silence", [new ChatParticipant(bob.Id)]),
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

    private static ServiceProvider CreateChatServices(
        InternalSystemDbContext database,
        TimeProvider timeProvider,
        IFileStorage? fileStorage = null,
        IChatAttachmentScanner? scanner = null,
        IChatEventPublisher? eventPublisher = null,
        INotificationOutboxWriter? notificationWriter = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Chat:Persistence:Enabled"] = "true",
            ["Chat:Attachments:MaxBytes"] = "1048576",
            ["Chat:Attachments:StagedFileMaxAgeSeconds"] = "3600",
            ["Chat:Attachments:ReconciliationIntervalSeconds"] = "300",
            ["Chat:Attachments:MaxReconciliationRowsPerCycle"] = "100",
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(timeProvider);
        services.AddSingleton(fileStorage ?? new RecordingFileStorage());
        services.AddSingleton(scanner ?? new FixedAttachmentScanner(ChatAttachmentScanDisposition.ScanFailed));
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
