using System.Data.Common;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Infrastructure;
using A.Square.InternalSystem.Chat.Persistence;
using A.Square.InternalSystem.FileStorage.Application;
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
    public async Task Notification_preference_defaults_off_and_enforces_employee_scope_and_concurrency()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        var initial = await repository.GetNotificationPreferenceAsync(Actor(alice), TestContext.Current.CancellationToken);
        Assert.True(initial.Succeeded);
        Assert.False(initial.Value!.DesktopNotificationsEnabled);
        Assert.Null(initial.Value.RowVersion);

        var enabled = await repository.UpdateNotificationPreferenceAsync(
            Actor(alice), new UpdateChatNotificationPreferenceCommand(true, null), TestContext.Current.CancellationToken);
        Assert.True(enabled.Succeeded);
        Assert.True(enabled.Value!.DesktopNotificationsEnabled);
        Assert.NotNull(enabled.Value.RowVersion);

        var bobPreference = await repository.GetNotificationPreferenceAsync(Actor(bob), TestContext.Current.CancellationToken);
        Assert.False(bobPreference.Value!.DesktopNotificationsEnabled);
        Assert.Null(bobPreference.Value.RowVersion);

        var stale = await repository.UpdateNotificationPreferenceAsync(
            Actor(alice), new UpdateChatNotificationPreferenceCommand(false, Guid.NewGuid()), TestContext.Current.CancellationToken);
        Assert.Equal(ChatOperationStatus.Conflict, stale.Status);

        var disabled = await repository.UpdateNotificationPreferenceAsync(
            Actor(alice), new UpdateChatNotificationPreferenceCommand(false, enabled.Value.RowVersion), TestContext.Current.CancellationToken);
        Assert.True(disabled.Succeeded);
        Assert.False(disabled.Value!.DesktopNotificationsEnabled);
        Assert.NotEqual(enabled.Value.RowVersion, disabled.Value.RowVersion);
    }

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
    public async Task Pinning_is_shared_and_delete_for_me_hides_the_message_only_from_the_caller()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var ct = TestContext.Current.CancellationToken;

        var group = await repository.CreateGroupAsync(
            Actor(alice), new CreateGroupConversationCommand("Pins", [new ChatParticipant(bob.Id)]), ct);
        var conversationId = group.Value!.Id;
        var first = (await repository.SendAsync(Actor(alice), conversationId, new SendChatMessageCommand(Guid.NewGuid(), "one", []), ct)).Value!;
        var second = (await repository.SendAsync(Actor(alice), conversationId, new SendChatMessageCommand(Guid.NewGuid(), "two", []), ct)).Value!;

        // Either member can pin, both see it, pinning twice changes nothing, and a non-member cannot reach it.
        var pinned = await repository.SetMessagePinnedAsync(Actor(bob), conversationId, first.Id, true, ct);
        Assert.True(pinned.Succeeded);
        Assert.NotNull(pinned.Value!.PinnedAt);
        Assert.Equal(bob.Id, pinned.Value.PinnedByEmployeeId);
        var again = await repository.SetMessagePinnedAsync(Actor(alice), conversationId, first.Id, true, ct);
        Assert.Equal(pinned.Value.PinnedAt, again.Value!.PinnedAt);
        Assert.Equal(ChatOperationStatus.NotFound, (await repository.SetMessagePinnedAsync(Actor(ceo), conversationId, first.Id, true, ct)).Status);

        var aliceView = await repository.ListMessagesAsync(Actor(alice), conversationId, null, null, 50, ct);
        Assert.NotNull(aliceView.Value!.Single(message => message.Id == first.Id).PinnedAt);
        Assert.Equal([first.Id], (await repository.ListPinnedMessagesAsync(Actor(alice), conversationId, ct)).Value!.Select(message => message.Id));
        Assert.Equal(ChatOperationStatus.NotFound, (await repository.ListPinnedMessagesAsync(Actor(ceo), conversationId, ct)).Status);
        Assert.Null((await repository.SetMessagePinnedAsync(Actor(alice), conversationId, first.Id, false, ct)).Value!.PinnedAt);
        Assert.Empty((await repository.ListPinnedMessagesAsync(Actor(bob), conversationId, ct)).Value!);

        // Delete for me: gone for Bob (list, last message), untouched for Alice, idempotent, and never for a non-member.
        Assert.True((await repository.HideMessageForMemberAsync(Actor(bob), conversationId, second.Id, ct)).Succeeded);
        Assert.True((await repository.HideMessageForMemberAsync(Actor(bob), conversationId, second.Id, ct)).Succeeded);
        Assert.Equal(ChatOperationStatus.NotFound, (await repository.HideMessageForMemberAsync(Actor(ceo), conversationId, second.Id, ct)).Status);

        var bobMessages = (await repository.ListMessagesAsync(Actor(bob), conversationId, null, null, 50, ct)).Value!;
        Assert.DoesNotContain(bobMessages, message => message.Id == second.Id);
        var aliceMessages = (await repository.ListMessagesAsync(Actor(alice), conversationId, null, null, 50, ct)).Value!;
        Assert.Contains(aliceMessages, message => message.Id == second.Id);

        var bobConversation = (await repository.ListForMemberAsync(Actor(bob), false, ct)).Value!.Single();
        Assert.Equal(first.Id, bobConversation.LastMessage!.Id);
        var aliceConversation = (await repository.ListForMemberAsync(Actor(alice), false, ct)).Value!.Single();
        Assert.Equal(second.Id, aliceConversation.LastMessage!.Id);

        // A message deleted for everyone can no longer be pinned.
        // (Pinning bumped the message's row version, so the delete must carry the current one.)
        var currentVersion = (await repository.ListMessagesAsync(Actor(alice), conversationId, null, null, 50, ct)).Value!
            .Single(message => message.Id == first.Id).RowVersion;
        var deleted = await repository.DeleteAsync(Actor(alice), conversationId, first.Id, currentVersion, ct);
        Assert.True(deleted.Succeeded);
        Assert.Equal(ChatOperationStatus.Conflict, (await repository.SetMessagePinnedAsync(Actor(alice), conversationId, first.Id, true, ct)).Status);
    }

    [Fact]
    public async Task Conversation_settings_cover_nicknames_mute_delivery_group_details_pictures_and_mutual_groups()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var ct = TestContext.Current.CancellationToken;

        var direct = (await repository.CreateDirectAsync(Actor(alice), new ChatParticipant(bob.Id), ct)).Value!;
        var group = (await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Delivery", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)], "  Ship it.  "),
            ct)).Value!;
        Assert.Equal("Ship it.", group.Description);

        // Direct nickname: private to the caller, about the other person only.
        Assert.True((await repository.SetNicknameAsync(Actor(alice), direct.Id, bob.Id, new SetChatNicknameCommand("  Bobby "), ct)).Succeeded);
        Assert.Equal(ChatOperationStatus.Validation, (await repository.SetNicknameAsync(Actor(alice), direct.Id, alice.Id, new SetChatNicknameCommand("Me"), ct)).Status);
        var aliceDirect = (await repository.ListForMemberAsync(Actor(alice), false, ct)).Value!.Single(c => c.Id == direct.Id);
        Assert.Equal("Bobby", aliceDirect.Participants.Single(p => p.EmployeeId == bob.Id).Nickname);
        var bobDirect = (await repository.ListForMemberAsync(Actor(bob), false, ct)).Value!.Single(c => c.Id == direct.Id);
        Assert.All(bobDirect.Participants, participant => Assert.Null(participant.Nickname));
        Assert.Equal(alice.DisplayName, bobDirect.Participants.Single(p => p.EmployeeId == alice.Id).DisplayName);

        // Group nickname: shared; a member names themself, the owner names anyone, another member cannot name others.
        Assert.True((await repository.SetNicknameAsync(Actor(bob), group.Id, bob.Id, new SetChatNicknameCommand("Bo"), ct)).Succeeded);
        Assert.Equal(ChatOperationStatus.Conflict, (await repository.SetNicknameAsync(Actor(bob), group.Id, ceo.Id, new SetChatNicknameCommand("Boss"), ct)).Status);
        Assert.True((await repository.SetNicknameAsync(Actor(alice), group.Id, ceo.Id, new SetChatNicknameCommand("Chief"), ct)).Succeeded);
        var ceoGroup = (await repository.ListForMemberAsync(Actor(ceo), false, ct)).Value!.Single(c => c.Id == group.Id);
        Assert.Equal("Bo", ceoGroup.Participants.Single(p => p.EmployeeId == bob.Id).Nickname);
        Assert.Equal("Chief", ceoGroup.Participants.Single(p => p.EmployeeId == ceo.Id).Nickname);
        Assert.True((await repository.SetNicknameAsync(Actor(bob), group.Id, bob.Id, new SetChatNicknameCommand("  "), ct)).Succeeded);
        Assert.Null((await repository.ListForMemberAsync(Actor(alice), false, ct)).Value!.Single(c => c.Id == group.Id).Participants.Single(p => p.EmployeeId == bob.Id).Nickname);

        // Mute is personal.
        Assert.True((await repository.SetMutedAsync(Actor(bob), direct.Id, true, ct)).Succeeded);
        Assert.True((await repository.SetMutedAsync(Actor(bob), direct.Id, true, ct)).Succeeded);
        Assert.True((await repository.ListForMemberAsync(Actor(bob), false, ct)).Value!.Single(c => c.Id == direct.Id).IsMuted);
        Assert.False((await repository.ListForMemberAsync(Actor(alice), false, ct)).Value!.Single(c => c.Id == direct.Id).IsMuted);
        Assert.True((await repository.SetMutedAsync(Actor(bob), direct.Id, false, ct)).Succeeded);
        Assert.Equal(ChatOperationStatus.NotFound, (await repository.SetMutedAsync(Actor(ceo), direct.Id, true, ct)).Status);

        // Delivery: monotonic, never beyond the latest message, and reading counts as delivered.
        var sent = (await repository.SendAsync(Actor(alice), direct.Id, new SendChatMessageCommand(Guid.NewGuid(), "hi", []), ct)).Value!;
        Assert.Equal(ChatOperationStatus.Validation, (await repository.MarkDeliveredAsync(Actor(bob), direct.Id, new MarkChatDeliveredCommand(sent.Sequence + 1), ct)).Status);
        Assert.True((await repository.MarkDeliveredAsync(Actor(bob), direct.Id, new MarkChatDeliveredCommand(sent.Sequence), ct)).Succeeded);
        var delivered = (await repository.ListForMemberAsync(Actor(alice), false, ct)).Value!.Single(c => c.Id == direct.Id);
        var bobParticipant = delivered.Participants.Single(p => p.EmployeeId == bob.Id);
        Assert.Equal(sent.Sequence, bobParticipant.LastDeliveredSequence);
        Assert.Equal(0, bobParticipant.LastReadSequence);
        Assert.True((await repository.MarkReadAsync(Actor(bob), direct.Id, new MarkChatReadCommand(sent.Sequence), ct)).Succeeded);
        Assert.Equal(sent.Sequence, (await repository.ListForMemberAsync(Actor(alice), false, ct)).Value!.Single(c => c.Id == direct.Id).Participants.Single(p => p.EmployeeId == bob.Id).LastReadSequence);

        // Group details and picture: owner or administrator only, groups only.
        Assert.Equal(ChatOperationStatus.Conflict, (await repository.UpdateGroupDetailsAsync(Actor(bob), group.Id, new UpdateChatGroupDetailsCommand("Hijack", null), ct)).Status);
        Assert.Equal(ChatOperationStatus.Conflict, (await repository.UpdateGroupDetailsAsync(Actor(alice), direct.Id, new UpdateChatGroupDetailsCommand("Nope", null), ct)).Status);
        Assert.Equal(ChatOperationStatus.Validation, (await repository.UpdateGroupDetailsAsync(Actor(alice), group.Id, new UpdateChatGroupDetailsCommand("   ", null), ct)).Status);
        Assert.True((await repository.UpdateGroupDetailsAsync(Actor(alice), group.Id, new UpdateChatGroupDetailsCommand("Delivery crew", null), ct)).Succeeded);
        var renamed = (await repository.ListForMemberAsync(Actor(bob), false, ct)).Value!.Single(c => c.Id == group.Id);
        Assert.Equal("Delivery crew", renamed.Title);
        Assert.Null(renamed.Description);

        // A real, decodable PNG: the server now re-decodes and re-encodes every picture as WebP, so a fixture
        // that only looks like an image by its leading bytes (the old fixture here) is correctly rejected.
        var png = EncodeTestPng(900, 600);
        Assert.Equal(ChatOperationStatus.Validation, (await repository.SetGroupPictureAsync(Actor(alice), group.Id, [1, 2, 3, 4], ct)).Status);
        Assert.Equal(ChatOperationStatus.Conflict, (await repository.SetGroupPictureAsync(Actor(bob), group.Id, png, ct)).Status);
        Assert.Equal(ChatOperationStatus.NotFound, (await repository.OpenGroupPictureAsync(Actor(bob), group.Id, ct)).Status);
        Assert.True((await repository.SetGroupPictureAsync(Actor(alice), group.Id, png, ct)).Succeeded);
        var picture = (await repository.OpenGroupPictureAsync(Actor(bob), group.Id, ct)).Value!;
        Assert.Equal("image/webp", picture.ContentType);
        Assert.NotEqual(png, picture.Content);
        var storedInfo = SixLabors.ImageSharp.Image.Identify(picture.Content);
        Assert.Equal(512, storedInfo.Width);
        Assert.Equal(512, storedInfo.Height);
        Assert.NotNull((await repository.ListForMemberAsync(Actor(bob), false, ct)).Value!.Single(c => c.Id == group.Id).PictureUpdatedAt);
        Assert.True((await repository.RemoveGroupPictureAsync(Actor(alice), group.Id, ct)).Succeeded);
        Assert.Equal(ChatOperationStatus.NotFound, (await repository.OpenGroupPictureAsync(Actor(bob), group.Id, ct)).Status);
        Assert.Null((await repository.ListForMemberAsync(Actor(bob), false, ct)).Value!.Single(c => c.Id == group.Id).PictureUpdatedAt);

        // Mutual groups: the shared group shows for the pair; nothing for a pair with no shared group.
        var mutual = (await repository.ListMutualGroupsAsync(Actor(alice), direct.Id, ct)).Value!;
        Assert.Equal([group.Id], mutual.Select(g => g.Id));
        Assert.Equal(3, mutual.Single().MemberCount);
        Assert.Equal(ChatOperationStatus.NotFound, (await repository.ListMutualGroupsAsync(Actor(ceo), direct.Id, ct)).Status);
    }

    [Fact]
    public async Task Reactions_accept_any_single_emoji_and_the_original_names()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var reactions = scope.ServiceProvider.GetRequiredService<IChatReactionService>();
        var ct = TestContext.Current.CancellationToken;

        var group = (await repository.CreateGroupAsync(Actor(alice), new CreateGroupConversationCommand("Emoji", [new ChatParticipant(bob.Id)]), ct)).Value!;
        var message = (await repository.SendAsync(Actor(alice), group.Id, new SendChatMessageCommand(Guid.NewGuid(), "hello", []), ct)).Value!;

        var fire = await reactions.SetAsync(Actor(alice), group.Id, message.Id, "🔥", ct);
        Assert.True(fire.Succeeded);
        Assert.Equal("🔥", Assert.Single(fire.Value!).Reaction);

        // Someone else picks a family emoji and an older client's name: each is one reaction, per person.
        Assert.True((await reactions.SetAsync(Actor(bob), group.Id, message.Id, "👨‍👩‍👧‍👦", ct)).Succeeded);
        var legacy = await reactions.SetAsync(Actor(bob), group.Id, message.Id, "love", ct);
        Assert.Equal(["love", "🔥"], legacy.Value!.Select(r => r.Reaction).Order(StringComparer.Ordinal));

        Assert.Equal(ChatOperationStatus.Validation, (await reactions.SetAsync(Actor(bob), group.Id, message.Id, "smile", ct)).Status);
        Assert.Equal(ChatOperationStatus.Validation, (await reactions.SetAsync(Actor(bob), group.Id, message.Id, "👍👍", ct)).Status);
    }

    [Fact]
    public async Task Participants_with_a_deactivated_account_are_marked_in_conversations()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var ct = TestContext.Current.CancellationToken;

        var direct = (await repository.CreateDirectAsync(Actor(alice), new ChatParticipant(bob.Id), ct)).Value!;
        var group = (await repository.CreateGroupAsync(Actor(alice), new CreateGroupConversationCommand("Team", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]), ct)).Value!;
        Assert.All(direct.Participants, participant => Assert.False(participant.IsDeactivated));

        bob.EmploymentStatus = EmploymentStatus.Deactivated;
        bob.DeactivatedAt = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(ct);

        var list = (await repository.ListForMemberAsync(Actor(alice), false, ct)).Value!;
        foreach (var conversation in list.Where(c => c.Id == direct.Id || c.Id == group.Id))
        {
            Assert.True(conversation.Participants.Single(p => p.EmployeeId == bob.Id).IsDeactivated);
            Assert.False(conversation.Participants.Single(p => p.EmployeeId == alice.Id).IsDeactivated);
        }

        Assert.False(list.Single(c => c.Id == group.Id).Participants.Single(p => p.EmployeeId == ceo.Id).IsDeactivated);
    }

    [Fact]
    public async Task Mentions_are_validated_persisted_and_notify_even_when_muted()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var outsider = NewEmployee("Outsider", DateTimeOffset.UtcNow);
        database.Employees.Add(outsider);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var writer = new RecordingNotificationOutboxWriter();
        await using var services = CreateChatServices(database, TimeProvider.System, notificationWriter: writer);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var ct = TestContext.Current.CancellationToken;

        var group = (await repository.CreateGroupAsync(
            Actor(alice),
            new CreateGroupConversationCommand("Mentions", [new ChatParticipant(bob.Id), new ChatParticipant(ceo.Id)]),
            ct)).Value!;

        // Bob mutes the group; a mention still reaches him (unlike an ordinary new-message notice).
        Assert.True((await repository.SetMutedAsync(Actor(bob), group.Id, true, ct)).Succeeded);

        // A non-member cannot be mentioned; mentioning yourself is silently dropped, not an error.
        var invalid = await repository.SendAsync(
            Actor(alice), group.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "hi", [], MentionedEmployeeIds: [outsider.Id]),
            ct);
        Assert.Equal(ChatOperationStatus.Validation, invalid.Status);

        var sent = await repository.SendAsync(
            Actor(alice), group.Id,
            new SendChatMessageCommand(Guid.NewGuid(), "hi @Bob and @Chief", [], MentionedEmployeeIds: [bob.Id, ceo.Id, alice.Id]),
            ct);
        Assert.True(sent.Succeeded);
        Assert.Equal(new[] { bob.Id, ceo.Id }.Order(), sent.Value!.MentionedEmployeeIds!.Order());

        // The mentions round-trip through a normal list read, not just the send response.
        var listed = (await repository.ListMessagesAsync(Actor(bob), group.Id, null, null, 50, ct)).Value!;
        Assert.Equal(new[] { bob.Id, ceo.Id }.Order(), Assert.Single(listed).MentionedEmployeeIds!.Order());

        Assert.Equal(2, writer.Calls.Count);
        Assert.All(writer.Calls, call => Assert.Equal("ChatMentioned", call.NotificationType));
        Assert.Contains(writer.Calls, call => call.RecipientEmail == bob.WorkEmail);
        Assert.Contains(writer.Calls, call => call.RecipientEmail == ceo.WorkEmail);
    }

    [Fact]
    public async Task Message_search_respects_visibility_filters_and_pagination()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        await using var services = CreateChatServices(database, TimeProvider.System);
        using var scope = services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var ct = TestContext.Current.CancellationToken;

        var group = (await repository.CreateGroupAsync(
            Actor(alice), new CreateGroupConversationCommand("Search", [new ChatParticipant(bob.Id)]), ct)).Value!;
        var direct = (await repository.CreateDirectAsync(Actor(alice), new ChatParticipant(ceo.Id), ct)).Value!;

        var findMe = (await repository.SendAsync(Actor(alice), group.Id, new SendChatMessageCommand(Guid.NewGuid(), "the quarterly roadmap is ready", []), ct)).Value!;
        var noise = (await repository.SendAsync(Actor(bob), group.Id, new SendChatMessageCommand(Guid.NewGuid(), "unrelated chatter", []), ct)).Value!;
        var toHide = (await repository.SendAsync(Actor(alice), group.Id, new SendChatMessageCommand(Guid.NewGuid(), "roadmap draft two", []), ct)).Value!;
        var toDelete = (await repository.SendAsync(Actor(alice), group.Id, new SendChatMessageCommand(Guid.NewGuid(), "roadmap draft three", []), ct)).Value!;
        var inDirect = (await repository.SendAsync(Actor(alice), direct.Id, new SendChatMessageCommand(Guid.NewGuid(), "roadmap for the CEO", []), ct)).Value!;

        Assert.True((await repository.HideMessageForMemberAsync(Actor(alice), group.Id, toHide.Id, ct)).Succeeded);
        Assert.True((await repository.DeleteAsync(Actor(alice), group.Id, toDelete.Id, toDelete.RowVersion, ct)).Succeeded);

        // Global search (no conversationId): both conversations, but not the hidden-for-me or deleted hit, and not
        // a non-matching message even in a searched conversation.
        var global = await repository.SearchMessagesAsync(Actor(alice), new SearchChatMessagesQuery("roadmap"), ct);
        Assert.True(global.Succeeded);
        Assert.Equal(2, global.Value!.TotalCount);
        Assert.Equal([inDirect.Id, findMe.Id], global.Value.Items.Select(item => item.Message.Id));
        Assert.DoesNotContain(global.Value.Items, item => item.Message.Id == noise.Id);
        Assert.Equal(group.Id, global.Value.Items.Single(item => item.Message.Id == findMe.Id).Conversation.Id);
        Assert.Equal(ChatConversationType.Direct, global.Value.Items.Single(item => item.Message.Id == inDirect.Id).Conversation.Type);

        // Scoped to one conversation: only that conversation's hit.
        var scoped = await repository.SearchMessagesAsync(
            Actor(alice), new SearchChatMessagesQuery("roadmap", ConversationId: group.Id), ct);
        Assert.Equal([findMe.Id], scoped.Value!.Items.Select(item => item.Message.Id));

        // A non-member cannot scope a search to a conversation they cannot see.
        var forbidden = await repository.SearchMessagesAsync(
            Actor(ceo), new SearchChatMessagesQuery("roadmap", ConversationId: group.Id), ct);
        Assert.Equal(ChatOperationStatus.NotFound, forbidden.Status);

        // "Hide for me" only hides toHide from Alice; Bob is still an active member and never hid it himself, so his
        // own search still finds it (newest first) alongside findMe - but never the deleted toDelete or the other
        // conversation's inDirect.
        var bobSearch = await repository.SearchMessagesAsync(Actor(bob), new SearchChatMessagesQuery("roadmap"), ct);
        Assert.Equal([toHide.Id, findMe.Id], bobSearch.Value!.Items.Select(item => item.Message.Id));

        // Sender filter.
        var bySender = await repository.SearchMessagesAsync(
            Actor(alice), new SearchChatMessagesQuery("roadmap", SenderEmployeeId: bob.Id), ct);
        Assert.Empty(bySender.Value!.Items);

        // Pagination: page size 1 over the 2 global hits.
        var page1 = await repository.SearchMessagesAsync(Actor(alice), new SearchChatMessagesQuery("roadmap", PageSize: 1), ct);
        Assert.Equal(2, page1.Value!.TotalCount);
        Assert.Equal(2, page1.Value.TotalPages);
        Assert.Single(page1.Value.Items);
        var page2 = await repository.SearchMessagesAsync(Actor(alice), new SearchChatMessagesQuery("roadmap", PageSize: 1, Page: 2), ct);
        Assert.Single(page2.Value!.Items);
        Assert.NotEqual(page1.Value.Items[0].Message.Id, page2.Value.Items[0].Message.Id);

        Assert.Equal(ChatOperationStatus.Validation, (await repository.SearchMessagesAsync(Actor(alice), new SearchChatMessagesQuery(""), ct)).Status);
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
        // One more query than before the deactivated-account flag: a single batched lookup of which of the returned
        // participants have a deactivated account, not one query per conversation, so this stays constant.
        Assert.Equal(6, commands.ReaderCount);
    }

    [Fact]
    public async Task Rejoined_member_cannot_download_attachment_from_before_visibility_point()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var storage = new RecordingObjectStore();
        var scanner = new FixedAttachmentScanner(FileScanVerdict.Clean);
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
    public async Task Chat_migration_rolls_back_and_reapplies_cleanly()
    {
        await using var databaseHandle = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);
        await using var database = databaseHandle.CreateDbContext();
        Assert.Equal("1", await ArchivedColumnCountAsync(database));
        Assert.Equal("1", await IndexCountAsync(database, "ux_chat_conversations_direct_pair"));

        await MigrateToAsync(database, PreChatMigration);

        Assert.Equal("0", await ScalarAsync(database,
            "SELECT count(*)::text AS \"Value\" FROM information_schema.tables WHERE table_schema = 'internal' AND table_name LIKE 'chat\\_%'"));

        await database.Database.MigrateAsync(TestContext.Current.CancellationToken);

        Assert.Equal("1", await ArchivedColumnCountAsync(database));
        Assert.Equal("1", await IndexCountAsync(database, "ux_chat_conversations_direct_pair"));
    }

    private static Task<string> IndexCountAsync(InternalSystemDbContext database, string indexName) =>
        ScalarAsync(database, "SELECT count(*)::text AS \"Value\" FROM pg_indexes WHERE schemaname = 'internal' AND indexname = {0}", indexName);

    private static Task<string> ArchivedColumnCountAsync(InternalSystemDbContext database) =>
        ScalarAsync(database,
            "SELECT count(*)::text AS \"Value\" FROM information_schema.columns WHERE table_schema = 'internal' AND table_name = 'chat_conversation_members' AND column_name = 'archived_at'");

    private const string PreChatMigration = "20260924232903_AddWebsiteSubmissions";

    private static Task MigrateToAsync(InternalSystemDbContext database, string targetMigration) =>
        Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions
            .GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(database.Database)
            .MigrateAsync(targetMigration, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Attachments_require_clean_storage_objects_and_remain_private_to_active_members()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, ceo) = await SeedEmployeesAsync(database);
        var storage = new RecordingObjectStore();
        var scanner = new FixedAttachmentScanner(FileScanVerdict.Clean);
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
        var storage = new RecordingObjectStore();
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
        var storage = new RecordingObjectStore();
        var scanner = new FixedAttachmentScanner(FileScanVerdict.Malicious);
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
        Assert.Equal("Malicious", await ScalarAsync(database, "SELECT scan_status AS \"Value\" FROM internal.stored_file_objects WHERE id = {0}", storedFileId));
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
        var storage = new RecordingObjectStore();
        IFileScanner scanner = scannerThrows
            ? new ThrowingAttachmentScanner()
            : new FixedAttachmentScanner(FileScanVerdict.Failed);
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
        var storage = new RecordingObjectStore();
        var scanner = new FixedAttachmentScanner(FileScanVerdict.Clean);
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
        var storage = new RecordingObjectStore();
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
            Assert.False(await storage.ExistsAsync(FileSystemChatContainer, key, TestContext.Current.CancellationToken), $"bytes for {key} were never removed");
        }
    }

    [Fact]
    public async Task Reconciliation_commits_deleted_state_before_removing_shared_storage_object()
    {
        await using var database = _testDatabase.CreateDbContext();
        var (alice, bob, _) = await SeedEmployeesAsync(database);
        var clock = new AdjustableTimeProvider(DateTimeOffset.Parse("2026-09-19T10:00:00Z"));
        var storage = new RecordingObjectStore();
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
        IFileObjectStore? objectStore = null,
        IFileScanner? scanner = null,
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
        services.AddSingleton(objectStore ?? new RecordingObjectStore());
        services.AddSingleton(scanner ?? new FixedAttachmentScanner(FileScanVerdict.Clean));
        if (eventPublisher is not null)
        {
            services.AddSingleton(eventPublisher);
        }
        if (notificationWriter is not null)
        {
            services.AddSingleton(notificationWriter);
        }
        services.AddSingleton<IInternalSystemDbSession>(database);
        services.AddSingleton(database);
        services.AddScoped<IStoredFileObjectService, DatabaseStoredFileObjectService>();
        services.AddInternalChatInfrastructure(configuration);
        return services.BuildServiceProvider(validateScopes: true);
    }

    private static byte[] EncodeTestPng(int width, int height)
    {
        using var image = new SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32>(width, height);
        using var stream = new MemoryStream();
        image.Save(stream, new SixLabors.ImageSharp.Formats.Png.PngEncoder());
        return stream.ToArray();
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

    private sealed class ThrowingAttachmentScanner : IFileScanner
    {
        public Task<FileScanVerdict> ScanAsync(
            Stream content,
            string originalFileName,
            CancellationToken cancellationToken) =>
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

    private sealed class FixedAttachmentScanner(FileScanVerdict verdict) : IFileScanner
    {
        public int ScanCount { get; private set; }

        public Task<FileScanVerdict> ScanAsync(
            Stream content,
            string originalFileName,
            CancellationToken cancellationToken)
        {
            _ = (content, originalFileName, cancellationToken);
            ScanCount++;
            return Task.FromResult(verdict);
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

    private const string FileSystemChatContainer = "chat";

    private sealed class RecordingObjectStore : IFileObjectStore
    {
        private readonly Dictionary<(string Container, string Key), byte[]> _files = [];

        public string ContainerName => FileSystemChatContainer;

        public int SaveCount { get; private set; }
        public int OpenReadCount { get; private set; }
        public int DeleteCount { get; private set; }
        public Func<string, Task>? BeforeDeleteAsync { get; set; }

        public async Task UploadAsync(
            string containerName,
            string blobKey,
            Stream content,
            string contentType,
            long sizeBytes,
            string sha256Hash,
            CancellationToken cancellationToken)
        {
            using var destination = new MemoryStream();
            await content.CopyToAsync(destination, cancellationToken);
            _files[(containerName, blobKey)] = destination.ToArray();
            SaveCount++;
        }

        public Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken) =>
            Task.FromResult(_files.ContainsKey((containerName, blobKey)));

        public Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken)
        {
            if (!_files.TryGetValue((containerName, blobKey), out var content))
            {
                throw new FileStorageNotFoundException();
            }

            OpenReadCount++;
            return Task.FromResult<Stream>(new MemoryStream(content, writable: false));
        }

        public async Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
        {
            if (BeforeDeleteAsync is not null)
            {
                await BeforeDeleteAsync(blobKey);
            }

            _files.Remove((containerName, blobKey));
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
