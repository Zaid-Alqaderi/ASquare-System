using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Infrastructure;
using A.Square.InternalSystem.FileStorage.Persistence.Configuration;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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
    public async Task Attachments_require_clean_storage_objects_and_remain_private_to_active_members()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var root = Path.Combine(Path.GetTempPath(), $"asquare-chat-tests-{Guid.NewGuid():N}");
        try
        {
            await using var services = CreateChatServices(database, TimeProvider.System, root);
            using var scope = services.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
            var attachments = scope.ServiceProvider.GetRequiredService<IChatAttachmentService>();
            var scanSink = scope.ServiceProvider.GetRequiredService<IChatAttachmentScanResultSink>();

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

            var pendingSend = await repository.SendAsync(
                Actor(alice), direct.Value.Id,
                new SendChatMessageCommand(Guid.NewGuid(), null, [upload.Value.AttachmentId]),
                TestContext.Current.CancellationToken);
            Assert.Equal(ChatOperationStatus.DependencyUnavailable, pendingSend.Status);

            var clean = await scanSink.ApplyAsync(upload.Value.AttachmentId, ChatAttachmentScanDisposition.Clean, TestContext.Current.CancellationToken);
            Assert.True(clean.Succeeded);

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
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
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

    private static ServiceProvider CreateChatServices(
        InternalSystemDbContext database,
        TimeProvider timeProvider,
        string? attachmentRoot = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Chat:Persistence:Enabled"] = "true",
            ["Chat:Attachments:RootPath"] = attachmentRoot,
            ["Chat:Attachments:MaxBytes"] = "1048576",
            ["Chat:Attachments:StagedFileMaxAgeSeconds"] = "3600",
            ["Chat:Attachments:ReconciliationIntervalSeconds"] = "300",
            ["Chat:Attachments:MaxReconciliationRowsPerCycle"] = "100",
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(timeProvider);
        services.AddScoped<IInternalSystemDbSession>(_ => database);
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

    private sealed class AdjustableTimeProvider(DateTimeOffset current) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => current;

        public void Advance(TimeSpan amount) => current = current.Add(amount);
    }
}
