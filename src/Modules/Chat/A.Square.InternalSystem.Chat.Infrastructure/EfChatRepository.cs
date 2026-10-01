using System.Data;
using System.Text.Json;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Persistence;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal sealed class EfChatRepository(
    IInternalSystemDbSession db,
    IChatParticipantDirectory participantDirectory,
    IChatAttachmentReferenceResolver attachmentResolver,
    IChatAvatarImageProcessor avatarImageProcessor,
    TimeProvider timeProvider,
    IChatEventPublisher eventPublisher,
    INotificationOutboxWriter notificationWriter,
    IOptions<ChatNotificationOptions> notificationOptions) : IChatRepository
{
    private const string UniqueViolation = "23505";
    private const string SerializationFailure = "40001";
    private const string DeadlockDetected = "40P01";
    private const string GroupMinimumMembers = "ASQ-CHAT-GROUP-MINIMUM-MEMBERS";

    public async Task<ChatOperationResult<ChatNotificationPreferenceDto>> GetNotificationPreferenceAsync(
        ChatActor actor,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor)) return Validation<ChatNotificationPreferenceDto>("ASQ-CHAT-INVALID-ACTOR");
        var preference = await db.Set<ChatNotificationPreferenceEntity>().AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.EmployeeId == actor.EmployeeId, cancellationToken);
        return ChatOperationResult<ChatNotificationPreferenceDto>.Success(preference is null
            ? new ChatNotificationPreferenceDto(false, null)
            : new ChatNotificationPreferenceDto(preference.DesktopNotificationsEnabled, preference.RowVersion));
    }

    public async Task<ChatOperationResult<ChatNotificationPreferenceDto>> UpdateNotificationPreferenceAsync(
        ChatActor actor,
        UpdateChatNotificationPreferenceCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || command.DesktopNotificationsEnabled is null)
            return Validation<ChatNotificationPreferenceDto>("ASQ-CHAT-INVALID-NOTIFICATION-PREFERENCE");

        var preference = await db.Set<ChatNotificationPreferenceEntity>()
            .SingleOrDefaultAsync(entity => entity.EmployeeId == actor.EmployeeId, cancellationToken);
        if (preference is null)
        {
            if (command.RowVersion is not null) return Conflict<ChatNotificationPreferenceDto>("ASQ-CHAT-STALE-NOTIFICATION-PREFERENCE");
            preference = new ChatNotificationPreferenceEntity
            {
                EmployeeId = actor.EmployeeId,
                DesktopNotificationsEnabled = command.DesktopNotificationsEnabled.Value,
                UpdatedAt = timeProvider.GetUtcNow(),
                RowVersion = Guid.NewGuid(),
            };
            db.Set<ChatNotificationPreferenceEntity>().Add(preference);
        }
        else
        {
            if (command.RowVersion is null || command.RowVersion != preference.RowVersion)
                return Conflict<ChatNotificationPreferenceDto>("ASQ-CHAT-STALE-NOTIFICATION-PREFERENCE");
            preference.DesktopNotificationsEnabled = command.DesktopNotificationsEnabled.Value;
            preference.UpdatedAt = timeProvider.GetUtcNow();
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<ChatNotificationPreferenceDto>("ASQ-CHAT-STALE-NOTIFICATION-PREFERENCE");
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            return Conflict<ChatNotificationPreferenceDto>("ASQ-CHAT-STALE-NOTIFICATION-PREFERENCE");
        }

        return ChatOperationResult<ChatNotificationPreferenceDto>.Success(
            new ChatNotificationPreferenceDto(preference.DesktopNotificationsEnabled, preference.RowVersion));
    }

    public async Task<ChatOperationResult<ChatConversationDto>> FindDirectAsync(
        ChatParticipant first,
        ChatParticipant second,
        CancellationToken cancellationToken)
    {
        try
        {
            var pair = ChatPairKey.Canonicalize(first, second);
            var conversation = await DirectQuery(pair.First, pair.Second)
                .Include(entity => entity.Members)
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);
            return conversation is null
                ? NotFound<ChatConversationDto>()
                : ChatOperationResult<ChatConversationDto>.Success(
                    await ToConversationDtoAsync(conversation, first.EmployeeId, cancellationToken));
        }
        catch (ArgumentException)
        {
            return Validation<ChatConversationDto>("ASQ-CHAT-INVALID-PARTICIPANT");
        }
    }

    public async Task<ChatOperationResult<IReadOnlyList<ChatConversationDto>>> ListForMemberAsync(
        ChatActor actor,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor))
        {
            return Validation<IReadOnlyList<ChatConversationDto>>("ASQ-CHAT-INVALID-ACTOR");
        }

        var memberships = await db.Set<ChatConversationMemberEntity>()
            .Include(member => member.Conversation)
            .AsNoTracking()
            .Where(member => member.EmployeeId == actor.EmployeeId
                && member.LeftAt == null
                // "Delete chat from me" hides the conversation until a new message (or a direct re-open) clears it.
                && member.DeletedAt == null
                && (includeArchived || member.ArchivedAt == null))
            .OrderByDescending(member => member.Conversation.CreatedAt)
            .ThenBy(member => member.Conversation.Id)
            .ToListAsync(cancellationToken);

        if (memberships.Count == 0)
        {
            return ChatOperationResult<IReadOnlyList<ChatConversationDto>>.Success([]);
        }

        var conversationIds = memberships.Select(member => member.ConversationId).ToArray();
        var participants = await db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .Where(member => conversationIds.Contains(member.ConversationId) && member.LeftAt == null)
            .OrderBy(member => member.DisplayNameSnapshot)
            .ThenBy(member => member.EmployeeId)
            .ToListAsync(cancellationToken);
        var latestMessageIds = await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .Where(message => conversationIds.Contains(message.ConversationId)
                && db.Set<ChatConversationMemberEntity>().Any(member =>
                    member.ConversationId == message.ConversationId
                    && member.EmployeeId == actor.EmployeeId
                    && member.LeftAt == null
                    && message.Sequence >= member.VisibleFromSequence)
                && !db.Set<ChatMessageHiddenEntity>().Any(hidden =>
                    hidden.MessageId == message.Id && hidden.EmployeeId == actor.EmployeeId)
                && !db.Set<ChatMessageEntity>().Any(newer =>
                    newer.ConversationId == message.ConversationId
                    && newer.Sequence > message.Sequence
                    && !db.Set<ChatMessageHiddenEntity>().Any(hidden =>
                        hidden.MessageId == newer.Id && hidden.EmployeeId == actor.EmployeeId)))
            .Select(message => message.Id)
            .ToListAsync(cancellationToken);
        var latestMessages = await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .Include(message => message.Attachments)
            .Include(message => message.Reactions)
            .Where(message => latestMessageIds.Contains(message.Id))
            .ToListAsync(cancellationToken);
        var unreadCounts = await (
                from message in db.Set<ChatMessageEntity>().AsNoTracking()
                join member in db.Set<ChatConversationMemberEntity>().AsNoTracking()
                    on message.ConversationId equals member.ConversationId
                where conversationIds.Contains(message.ConversationId)
                    && member.EmployeeId == actor.EmployeeId
                    && member.LeftAt == null
                    && message.Sequence > member.LastReadSequence
                    && message.Sequence >= member.VisibleFromSequence
                    && message.DeletedAt == null
                    // Your own messages are never "unread" for you (they would otherwise badge every device you send from).
                    && message.SenderEmployeeId != actor.EmployeeId
                    && !db.Set<ChatMessageHiddenEntity>().Any(hidden =>
                        hidden.MessageId == message.Id && hidden.EmployeeId == actor.EmployeeId)
                group message by message.ConversationId
                into grouped
                select new { ConversationId = grouped.Key, Count = grouped.LongCount() })
            .ToDictionaryAsync(item => item.ConversationId, item => item.Count, cancellationToken);

        var participantsByConversation = participants
            .GroupBy(member => member.ConversationId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<ChatConversationMemberEntity>)group.ToArray());
        var latestByConversation = latestMessages.ToDictionary(message => message.ConversationId);
        var deactivated = await DeactivatedAmongAsync(participants.Select(member => member.EmployeeId), cancellationToken);
        var result = memberships.Select(membership => ToConversationDto(
                membership.Conversation,
                membership,
                latestByConversation.GetValueOrDefault(membership.ConversationId),
                unreadCounts.GetValueOrDefault(membership.ConversationId),
                participantsByConversation.GetValueOrDefault(membership.ConversationId) ?? [],
                deactivated))
            .ToArray();
        return ChatOperationResult<IReadOnlyList<ChatConversationDto>>.Success(result);
    }

    public Task<ChatOperationResult<bool>> ArchiveAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken) =>
        SetMemberArchivedAsync(actor, conversationId, archived: true, cancellationToken);

    public Task<ChatOperationResult<bool>> UnarchiveAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken) =>
        SetMemberArchivedAsync(actor, conversationId, archived: false, cancellationToken);

    /// <summary>
    /// Archive is a personal view flag on the actor's own membership row (D4). It never locks the
    /// conversation, never touches other members and is idempotent.
    /// </summary>
    private async Task<ChatOperationResult<bool>> SetMemberArchivedAsync(
        ChatActor actor,
        Guid conversationId,
        bool archived,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-ARCHIVE");
        }

        var membership = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (membership is null)
        {
            return NotFound<bool>();
        }

        if ((membership.ArchivedAt is not null) == archived)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        membership.ArchivedAt = archived ? timeProvider.GetUtcNow() : null;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<ChatConversationDto>> CreateDirectAsync(
        ChatActor actor,
        ChatParticipant other,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor))
        {
            return Validation<ChatConversationDto>("ASQ-CHAT-INVALID-ACTOR");
        }

        try
        {
            var actorParticipant = new ChatParticipant(actor.EmployeeId);
            var pair = ChatPairKey.Canonicalize(actorParticipant, other);
            var otherSnapshot = await participantDirectory.FindActiveAsync(other, cancellationToken);
            if (otherSnapshot is null)
            {
                return NotFound<ChatConversationDto>();
            }

            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);
            var existing = await DirectQuery(pair.First, pair.Second)
                .Include(entity => entity.Members)
                .SingleOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                // D4/D5: reopening reuses the conversation and unarchives it for the caller only.
                // It also brings back a chat the caller had deleted for themselves (history stays cleared).
                var callerMembership = existing.Members.SingleOrDefault(member =>
                    member.EmployeeId == actor.EmployeeId && member.LeftAt == null);
                if (callerMembership is { ArchivedAt: not null } or { DeletedAt: not null })
                {
                    callerMembership.ArchivedAt = null;
                    callerMembership.DeletedAt = null;
                    await db.SaveChangesAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
                return ChatOperationResult<ChatConversationDto>.Success(
                    await ToConversationDtoAsync(existing, actor.EmployeeId, cancellationToken));
            }

            var now = timeProvider.GetUtcNow();
            var conversation = new ChatConversationEntity
            {
                Id = Guid.NewGuid(),
                ConversationType = ChatConversationType.Direct,
                CreatedByEmployeeId = actor.EmployeeId,
                DirectFirstEmployeeId = pair.First.EmployeeId,
                DirectSecondEmployeeId = pair.Second.EmployeeId,
                CreatedAt = now,
            };
            conversation.Members.Add(Member(
                conversation.Id,
                actorParticipant,
                actor.DisplayName,
                ChatMembershipRole.Member,
                actor.EmployeeId,
                now,
                0));
            conversation.Members.Add(Member(
                conversation.Id,
                other,
                otherSnapshot.DisplayName,
                ChatMembershipRole.Member,
                actor.EmployeeId,
                now,
                0));
            db.Add(conversation);
            var membershipEvent = MembershipEvent(conversation.Id, actor.EmployeeId, now);
            db.Add(membershipEvent);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                foreach (var member in conversation.Members)
                {
                    member.VisibleFromEventPosition = membershipEvent.Position;
                }

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                var dto = await ToConversationDtoAsync(conversation, actor.EmployeeId, cancellationToken);
                await PublishMembershipChangedAsync(conversation.Id, actor.EmployeeId, now);
                return ChatOperationResult<ChatConversationDto>.Success(dto);
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception))
            {
                await transaction.RollbackAsync(cancellationToken);
                db.ChangeTracker.Clear();
                var winner = await DirectQuery(pair.First, pair.Second)
                    .Include(entity => entity.Members)
                    .AsNoTracking()
                    .SingleOrDefaultAsync(cancellationToken);
                return winner is null
                    ? Conflict<ChatConversationDto>("ASQ-CHAT-DIRECT-RACE")
                    : ChatOperationResult<ChatConversationDto>.Success(
                        await ToConversationDtoAsync(winner, actor.EmployeeId, cancellationToken));
            }
        }
        catch (ArgumentException)
        {
            return Validation<ChatConversationDto>("ASQ-CHAT-INVALID-DIRECT");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<ChatConversationDto>("ASQ-CHAT-RETRY");
        }
    }

    public async Task<ChatOperationResult<ChatConversationDto>> CreateGroupAsync(
        ChatActor actor,
        CreateGroupConversationCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor))
        {
            return Validation<ChatConversationDto>("ASQ-CHAT-INVALID-ACTOR");
        }

        try
        {
            var title = ChatConversationRules.NormalizeGroupTitle(command.Title);
            var description = ChatConversationRules.NormalizeDescription(command.Description);
            var actorParticipant = new ChatParticipant(actor.EmployeeId);
            var participants = ChatConversationRules.DistinctMembers(
                (command.InitialMembers ?? []).Append(actorParticipant));
            if (participants.Count < ChatConversationRules.MinimumActiveGroupMembers)
            {
                return Validation<ChatConversationDto>(GroupMinimumMembers);
            }

            var snapshots = new Dictionary<Guid, string>
            {
                [actor.EmployeeId] = actor.DisplayName,
            };
            foreach (var participant in participants)
            {
                if (participant.EmployeeId == actor.EmployeeId)
                {
                    continue;
                }

                var active = await participantDirectory.FindActiveAsync(participant, cancellationToken);
                if (active is null)
                {
                    return NotFound<ChatConversationDto>();
                }

                snapshots[participant.EmployeeId] = active.DisplayName;
            }

            var now = timeProvider.GetUtcNow();
            var conversation = new ChatConversationEntity
            {
                Id = Guid.NewGuid(),
                ConversationType = ChatConversationType.Group,
                Title = title,
                Description = description,
                CreatedByEmployeeId = actor.EmployeeId,
                CreatedAt = now,
            };
            foreach (var participant in participants)
            {
                conversation.Members.Add(Member(
                    conversation.Id,
                    participant,
                    snapshots[participant.EmployeeId],
                    participant.EmployeeId == actor.EmployeeId
                        ? ChatMembershipRole.Owner
                        : ChatMembershipRole.Member,
                    actor.EmployeeId,
                    now,
                    0));
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            db.Add(conversation);
            var membershipEvent = MembershipEvent(conversation.Id, actor.EmployeeId, now);
            db.Add(membershipEvent);
            await db.SaveChangesAsync(cancellationToken);
            foreach (var member in conversation.Members)
            {
                member.VisibleFromEventPosition = membershipEvent.Position;
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            var dto = await ToConversationDtoAsync(conversation, actor.EmployeeId, cancellationToken);
            await PublishMembershipChangedAsync(conversation.Id, actor.EmployeeId, now);
            return ChatOperationResult<ChatConversationDto>.Success(dto);
        }
        catch (ArgumentException)
        {
            return Validation<ChatConversationDto>("ASQ-CHAT-INVALID-GROUP");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<ChatConversationDto>("ASQ-CHAT-RETRY");
        }
    }

    public async Task<ChatOperationResult<ChatMessageDto>> SendAsync(
        ChatActor actor,
        Guid conversationId,
        SendChatMessageCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor))
        {
            return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-ACTOR");
        }

        try
        {
            if (!IsUuidV4(command.ClientMessageId))
            {
                return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-CLIENT-ID");
            }

            var attachmentIds = (command.AttachmentIds ?? []).Distinct().ToArray();
            if (attachmentIds.Any(id => id == Guid.Empty))
            {
                return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-ATTACHMENT");
            }

            if (command.ReplyToMessageId == Guid.Empty)
            {
                return Validation<ChatMessageDto>(ChatReplyRules.InvalidTargetErrorCode);
            }

            if (attachmentIds.Length > 0)
            {
                var resolved = await attachmentResolver.ResolveUsableAsync(
                    actor,
                    conversationId,
                    attachmentIds,
                    cancellationToken);
                if (resolved is null
                    || resolved.Count != attachmentIds.Length
                    || !resolved.Select(reference => reference.AttachmentId)
                        .ToHashSet()
                        .SetEquals(attachmentIds))
                {
                    return DependencyUnavailable<ChatMessageDto>("ASQ-CHAT-ATTACHMENTS-UNAVAILABLE");
                }
            }

            var body = ChatMessageRules.NormalizeBody(command.Body, attachmentIds.Length > 0);
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);
            var conversation = await db.Set<ChatConversationEntity>()
                .Include(entity => entity.Members)
                .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
            var membership = conversation?.Members.SingleOrDefault(member =>
                member.EmployeeId == actor.EmployeeId && member.LeftAt == null);
            if (conversation is null || membership is null)
            {
                return NotFound<ChatMessageDto>();
            }

            var existing = await db.Set<ChatMessageEntity>()
                .Include(message => message.Attachments)
            .Include(message => message.Reactions)
            .Include(message => message.Mentions)
                .SingleOrDefaultAsync(message =>
                    message.ConversationId == conversationId
                    && message.SenderEmployeeId == actor.EmployeeId
                    && message.ClientMessageId == command.ClientMessageId,
                    cancellationToken);
            if (existing is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return ChatOperationResult<ChatMessageDto>.Success(ToMessageDto(
                    existing,
                    await ResolveRepliesAsync([existing], membership.VisibleFromSequence, cancellationToken)));
            }

            // A reply must quote a message of this same conversation that the sender can see. A missing,
            // foreign or invisible target all fail the same way, so the check reveals nothing about other chats.
            if (command.ReplyToMessageId is { } replyTargetId
                && !await db.Set<ChatMessageEntity>().AnyAsync(
                    target => target.Id == replyTargetId
                        && target.ConversationId == conversationId
                        && target.Sequence >= membership.VisibleFromSequence,
                    cancellationToken))
            {
                return Validation<ChatMessageDto>(ChatReplyRules.InvalidTargetErrorCode);
            }

            // @mentions: each must be a distinct, currently-active member of this conversation, and never the
            // sender (mentioning yourself is meaningless, not an error - it is silently dropped).
            var mentionIds = (command.MentionedEmployeeIds ?? [])
                .Distinct()
                .Where(id => id != actor.EmployeeId)
                .ToArray();
            if (mentionIds.Length > ChatMessageRules.MaxMentions)
            {
                return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-MENTION");
            }

            if (mentionIds.Length > 0)
            {
                var activeMemberIds = conversation.Members
                    .Where(member => member.LeftAt == null)
                    .Select(member => member.EmployeeId)
                    .ToHashSet();
                if (mentionIds.Any(id => id == Guid.Empty || !activeMemberIds.Contains(id)))
                {
                    return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-MENTION");
                }
            }

            var latest = await LatestSequenceAsync(conversationId, cancellationToken);
            var now = timeProvider.GetUtcNow();
            var message = new ChatMessageEntity
            {
                Id = Guid.NewGuid(),
                ConversationId = conversationId,
                Sequence = latest + 1,
                SenderEmployeeId = actor.EmployeeId,
                SenderDisplayNameSnapshot = actor.DisplayName,
                ClientMessageId = command.ClientMessageId,
                ReplyToMessageId = command.ReplyToMessageId,
                Body = body,
                CreatedAt = now,
            };
            if (attachmentIds.Length > 0)
            {
                var staged = await db.Set<ChatAttachmentEntity>()
                    .Where(attachment => attachment.ConversationId == conversationId
                        && attachment.MessageId == null
                        && attachment.UploadedByEmployeeId == actor.EmployeeId
                        && attachment.DeletedAt == null
                        && attachment.ScanState == ChatAttachmentRules.CleanScanState
                        && attachment.StoredFileObject.ScanStatus == "Clean"
                        && attachmentIds.Contains(attachment.Id))
                    .ToListAsync(cancellationToken);
                if (staged.Count != attachmentIds.Length)
                {
                    return DependencyUnavailable<ChatMessageDto>("ASQ-CHAT-ATTACHMENTS-UNAVAILABLE");
                }

                foreach (var attachment in staged)
                {
                    attachment.MessageId = message.Id;
                }
            }

            db.Add(message);
            foreach (var mentionedId in mentionIds)
            {
                db.Add(new ChatMessageMentionEntity { MessageId = message.Id, EmployeeId = mentionedId });
            }

            db.Add(MessageEvent(conversationId, message.Id, "message.created", message.Sequence, actor.EmployeeId, now));
            db.TouchRowVersion(conversation);

            // D5: a new message unarchives the conversation for every active member (sender
            // included), in the same transaction as the message insert. The same message also brings back a
            // chat a member had deleted for themselves (their cleared history stays cleared).
            foreach (var resurfacedMember in conversation.Members.Where(member =>
                         member.LeftAt == null && (member.ArchivedAt is not null || member.DeletedAt is not null)))
            {
                resurfacedMember.ArchivedAt = null;
                resurfacedMember.DeletedAt = null;
            }

            // Notify the other participant of a direct message (best-effort: skip if email
            // is missing; notification row committed atomically with the message).
            if (conversation.ConversationType == ChatConversationType.Direct)
            {
                var otherMember = conversation.Members.FirstOrDefault(m =>
                    m.EmployeeId != actor.EmployeeId && m.LeftAt == null);
                if (otherMember is not null && otherMember.MutedAt is null)
                {
                    var recipientEmail = await FindWorkEmailAsync(otherMember.EmployeeId, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(recipientEmail))
                    {
                        notificationWriter.Enqueue(
                            ChatNotificationTypes.DirectMessage,
                            recipientEmail,
                            ChatNotificationAggregateTypes.ChatMessage,
                            message.Id,
                            JsonSerializer.Serialize(new
                            {
                                conversationId,
                                messageId = message.Id,
                                senderName = actor.DisplayName,
                                preview = PreviewBody(body),
                            }),
                            now);
                    }
                }
            }

            // A mention is a deliberate, addressed notice, so it goes out even if the recipient muted the
            // conversation - a mention in a muted channel is exactly the case a person still wants to hear about.
            foreach (var mentionedId in mentionIds)
            {
                var mentionedEmail = await FindWorkEmailAsync(mentionedId, cancellationToken);
                if (string.IsNullOrWhiteSpace(mentionedEmail))
                {
                    continue;
                }

                notificationWriter.Enqueue(
                    ChatNotificationTypes.Mentioned,
                    mentionedEmail,
                    ChatNotificationAggregateTypes.ChatMessage,
                    message.Id,
                    JsonSerializer.Serialize(new
                    {
                        conversationId,
                        messageId = message.Id,
                        senderName = actor.DisplayName,
                        preview = PreviewBody(body),
                    }),
                    now);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            var replies = await ResolveRepliesAsync([message], membership.VisibleFromSequence, cancellationToken);
            var dto = ToMessageDto(message, replies);
            await eventPublisher.PublishAsync(
                new ChatRealtimeEvent(
                    conversationId,
                    "message.created",
                    message.Sequence,
                    dto,
                    actor.EmployeeId,
                    now,
                    ReplyRedaction: RedactionFor(dto, replies)),
                CancellationToken.None);
            return ChatOperationResult<ChatMessageDto>.Success(dto);
        }
        catch (ArgumentException)
        {
            return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-MESSAGE");
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-ATTACHMENT-RACE");
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            db.ChangeTracker.Clear();
            var replay = await db.Set<ChatMessageEntity>()
                .Include(message => message.Attachments)
            .Include(message => message.Reactions)
            .Include(message => message.Mentions)
                .AsNoTracking()
                .SingleOrDefaultAsync(message =>
                    message.ConversationId == conversationId
                    && message.SenderEmployeeId == actor.EmployeeId
                    && message.ClientMessageId == command.ClientMessageId,
                    cancellationToken);
            var replayViewer = replay is null
                ? null
                : await ActiveMembershipAsync(actor, conversationId, cancellationToken);
            return replay is null || replayViewer is null
                ? Conflict<ChatMessageDto>("ASQ-CHAT-MESSAGE-RACE")
                : ChatOperationResult<ChatMessageDto>.Success(ToMessageDto(
                    replay,
                    await ResolveRepliesAsync([replay], replayViewer.VisibleFromSequence, cancellationToken)));
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-RETRY");
        }
    }

    public Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(
        ChatActor actor,
        Guid conversationId,
        long? beforeSequence,
        int limit,
        CancellationToken cancellationToken) =>
        ListMessagesAsync(actor, conversationId, beforeSequence, null, limit, cancellationToken);

    public async Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(
        ChatActor actor,
        Guid conversationId,
        long? beforeSequence,
        long? afterSequence,
        int limit,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor)
            || limit is < 1 or > 100
            || beforeSequence is <= 0
            || afterSequence is <= 0
            || (beforeSequence is not null && afterSequence is not null))
        {
            return Validation<IReadOnlyList<ChatMessageDto>>("ASQ-CHAT-INVALID-HISTORY-REQUEST");
        }

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (member is null)
        {
            return NotFound<IReadOnlyList<ChatMessageDto>>();
        }

        var query = db.Set<ChatMessageEntity>()
            .Include(message => message.Attachments)
            .Include(message => message.Reactions)
            .Include(message => message.Mentions)
            .AsNoTracking()
            .Where(message => message.ConversationId == conversationId
                && message.Sequence >= member.VisibleFromSequence
                && !db.Set<ChatMessageHiddenEntity>().Any(hidden =>
                    hidden.MessageId == message.Id && hidden.EmployeeId == actor.EmployeeId));
        if (beforeSequence is not null)
        {
            query = query.Where(message => message.Sequence < beforeSequence.Value);
        }

        if (afterSequence is not null)
        {
            query = query.Where(message => message.Sequence > afterSequence.Value);
        }

        var messages = await (afterSequence is null
                ? query.OrderByDescending(message => message.Sequence)
                : query.OrderBy(message => message.Sequence))
            .Take(limit)
            .ToListAsync(cancellationToken);
        // One batched lookup for every quoted message on the page.
        var replies = await ResolveRepliesAsync(messages, member.VisibleFromSequence, cancellationToken);
        return ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Success(
            messages.Select(message => ToMessageDto(message, replies)).ToArray());
    }

    public async Task<ChatOperationResult<ChatEventPageDto>> ListEventsAsync(
        ChatActor actor,
        Guid conversationId,
        long afterPosition,
        int limit,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor)
            || conversationId == Guid.Empty
            || afterPosition < 0
            || limit is < 1 or > 100)
        {
            return Validation<ChatEventPageDto>("ASQ-CHAT-INVALID-EVENT-REQUEST");
        }

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (member is null)
        {
            return NotFound<ChatEventPageDto>();
        }

        var events = await db.Set<ChatMessageEventEntity>()
            .AsNoTracking()
            .Include(eventEntity => eventEntity.Message)
                .ThenInclude(message => message!.Attachments)
            .Include(eventEntity => eventEntity.Message)
                .ThenInclude(message => message!.Reactions)
            .Include(eventEntity => eventEntity.Message)
                .ThenInclude(message => message!.Mentions)
            .Where(eventEntity => eventEntity.ConversationId == conversationId
                && eventEntity.Position > afterPosition
                && eventEntity.Position >= member.VisibleFromEventPosition
                && (eventEntity.EventType == "conversation.membershipChanged"
                    || eventEntity.Sequence >= member.VisibleFromSequence)
                && (eventEntity.MessageId == null
                    || !db.Set<ChatMessageHiddenEntity>().Any(hidden =>
                        hidden.MessageId == eventEntity.MessageId && hidden.EmployeeId == actor.EmployeeId)))
            .OrderBy(eventEntity => eventEntity.Position)
            .Take(limit)
            .ToListAsync(cancellationToken);
        var replies = await ResolveRepliesAsync(
            events.Where(eventEntity => eventEntity.Message is not null).Select(eventEntity => eventEntity.Message!),
            member.VisibleFromSequence,
            cancellationToken);
        var items = events.Select(eventEntity => ToEventDto(eventEntity, replies)).ToArray();
        return ChatOperationResult<ChatEventPageDto>.Success(
            new ChatEventPageDto(
                items,
                items.Length == 0 ? afterPosition : items[^1].Position));
    }

    public async Task<ChatOperationResult<bool>> AddMemberAsync(
        ChatActor actor,
        Guid conversationId,
        AddChatMemberCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || !command.Member.IsValid)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-MEMBER");
        }

        var active = await participantDirectory.FindActiveAsync(command.Member, cancellationToken);
        if (active is null)
        {
            return NotFound<bool>();
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        var actorMember = conversation?.Members.SingleOrDefault(member =>
            member.EmployeeId == actor.EmployeeId && member.LeftAt == null);
        if (conversation is null || actorMember is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ConversationType != ChatConversationType.Group
            || actorMember.MembershipRole is not (ChatMembershipRole.Owner or ChatMembershipRole.Administrator))
        {
            return Conflict<bool>("ASQ-CHAT-MEMBERSHIP-MANAGEMENT-FORBIDDEN");
        }

        if (conversation.Members.Any(member =>
                member.EmployeeId == command.Member.EmployeeId && member.LeftAt == null))
        {
            return Conflict<bool>("ASQ-CHAT-MEMBER-ALREADY-ACTIVE");
        }

        var now = timeProvider.GetUtcNow();
        var visibleFrom = await LatestSequenceAsync(conversationId, cancellationToken) + 1;
        // Rejoining is a new dated membership. The partial active-membership
        // index permits this while retaining the departed row as history.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var addedMember = Member(
            conversationId,
            command.Member,
            active.DisplayName,
            ChatMembershipRole.Member,
            actor.EmployeeId,
            now,
            visibleFrom);
        db.Add(addedMember);

        db.TouchRowVersion(conversation);
        var membershipEvent = MembershipEvent(conversationId, actor.EmployeeId, now);
        db.Add(membershipEvent);

        // Notify the new member they were added (committed atomically in the transaction).
        var addedMemberEmail = await FindWorkEmailAsync(command.Member.EmployeeId, cancellationToken);
        if (!string.IsNullOrWhiteSpace(addedMemberEmail))
        {
            notificationWriter.Enqueue(
                ChatNotificationTypes.MemberAdded,
                addedMemberEmail,
                ChatNotificationAggregateTypes.ChatMembership,
                membershipEvent.Id,
                JsonSerializer.Serialize(new
                {
                    conversationId,
                    conversationTitle = conversation.Title ?? string.Empty,
                    actorName = actor.DisplayName,
                }),
                now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            addedMember.VisibleFromEventPosition = membershipEvent.Position;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-CONVERSATION");
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            return Conflict<bool>("ASQ-CHAT-MEMBER-ALREADY-ACTIVE");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        await PublishMembershipChangedAsync(conversationId, actor.EmployeeId, now);
        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<bool>> ChangeMemberRoleAsync(
        ChatActor actor,
        Guid conversationId,
        ChatParticipant member,
        ChangeChatMemberRoleCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || !member.IsValid)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-MEMBER-ROLE");
        }

        if (command.Role is not (ChatMembershipRole.Administrator or ChatMembershipRole.Member))
        {
            return Validation<bool>("ASQ-CHAT-INVALID-MEMBER-ROLE");
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        var actorMember = conversation?.Members.SingleOrDefault(current =>
            current.EmployeeId == actor.EmployeeId && current.LeftAt == null);
        var target = conversation?.Members.SingleOrDefault(current =>
            current.EmployeeId == member.EmployeeId && current.LeftAt == null);
        if (conversation is null || actorMember is null || target is null)
        {
            return NotFound<bool>();
        }

        // Only the owner may appoint or remove administrators. Administrators
        // retain membership management, but cannot change role authority.
        if (conversation.ConversationType != ChatConversationType.Group
            || actorMember.MembershipRole != ChatMembershipRole.Owner)
        {
            return Conflict<bool>("ASQ-CHAT-ROLE-MANAGEMENT-FORBIDDEN");
        }

        if (target.MembershipRole == ChatMembershipRole.Owner)
        {
            return Conflict<bool>("ASQ-CHAT-OWNER-ROLE-IMMUTABLE");
        }

        if (target.MembershipRole == command.Role)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        target.MembershipRole = command.Role;
        db.TouchRowVersion(conversation);
        var now = timeProvider.GetUtcNow();
        db.Add(MembershipEvent(conversationId, actor.EmployeeId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-CONVERSATION");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        await PublishMembershipChangedAsync(conversationId, actor.EmployeeId, now);
        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<bool>> RemoveMemberAsync(
        ChatActor actor,
        Guid conversationId,
        ChatParticipant member,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || !member.IsValid)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-MEMBER");
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        var actorMember = conversation?.Members.SingleOrDefault(current =>
            current.EmployeeId == actor.EmployeeId && current.LeftAt == null);
        var target = conversation?.Members.SingleOrDefault(current =>
            current.EmployeeId == member.EmployeeId && current.LeftAt == null);
        if (conversation is null || actorMember is null || target is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ConversationType != ChatConversationType.Group
            || actorMember.MembershipRole is not (ChatMembershipRole.Owner or ChatMembershipRole.Administrator))
        {
            return Conflict<bool>("ASQ-CHAT-MEMBERSHIP-MANAGEMENT-FORBIDDEN");
        }

        if (target.MembershipRole == ChatMembershipRole.Owner)
        {
            return Conflict<bool>("ASQ-CHAT-OWNER-TRANSFER-REQUIRED");
        }

        if (WouldDropBelowMinimum(conversation))
        {
            return Conflict<bool>(GroupMinimumMembers);
        }

        var now = timeProvider.GetUtcNow();
        target.LeftAt = now;
        db.TouchRowVersion(conversation);
        var removeMembershipEvent = MembershipEvent(conversationId, actor.EmployeeId, now);
        db.Add(removeMembershipEvent);

        // Notify the removed member (committed atomically with the removal).
        var removedEmail = await FindWorkEmailAsync(target.EmployeeId, cancellationToken);
        if (!string.IsNullOrWhiteSpace(removedEmail))
        {
            notificationWriter.Enqueue(
                ChatNotificationTypes.MemberRemoved,
                removedEmail,
                ChatNotificationAggregateTypes.ChatMembership,
                removeMembershipEvent.Id,
                JsonSerializer.Serialize(new
                {
                    conversationId,
                    conversationTitle = conversation.Title ?? string.Empty,
                }),
                now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-CONVERSATION");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        await PublishMembershipChangedAsync(
            conversationId,
            actor.EmployeeId,
            now,
            member.EmployeeId);
        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<bool>> LeaveAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-LEAVE");
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        var membership = conversation?.Members.SingleOrDefault(current =>
            current.EmployeeId == actor.EmployeeId && current.LeftAt == null);
        if (conversation is null || membership is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ConversationType != ChatConversationType.Group)
        {
            return Conflict<bool>("ASQ-CHAT-DIRECT-IMMUTABLE");
        }

        if (membership.MembershipRole == ChatMembershipRole.Owner)
        {
            return Conflict<bool>("ASQ-CHAT-OWNER-TRANSFER-REQUIRED");
        }

        if (WouldDropBelowMinimum(conversation))
        {
            return Conflict<bool>(GroupMinimumMembers);
        }

        var now = timeProvider.GetUtcNow();
        membership.LeftAt = now;
        db.TouchRowVersion(conversation);
        db.Add(MembershipEvent(conversationId, actor.EmployeeId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-CONVERSATION");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        // The leaver is no longer in the audience, so name them explicitly to receive the
        // membership change once, matching the removed-member behavior.
        await PublishMembershipChangedAsync(conversationId, actor.EmployeeId, now, actor.EmployeeId);
        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<bool>> TransferOwnershipAsync(
        ChatActor actor,
        Guid conversationId,
        TransferChatOwnershipCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || !command.NewOwner.IsValid)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-OWNER");
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        var currentOwner = conversation?.Members.SingleOrDefault(member =>
            member.EmployeeId == actor.EmployeeId
            && member.LeftAt == null
            && member.MembershipRole == ChatMembershipRole.Owner);
        var newOwner = conversation?.Members.SingleOrDefault(member =>
            member.EmployeeId == command.NewOwner.EmployeeId && member.LeftAt == null);
        if (conversation is null || currentOwner is null || newOwner is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ConversationType != ChatConversationType.Group)
        {
            return Conflict<bool>("ASQ-CHAT-DIRECT-IMMUTABLE");
        }

        var now = timeProvider.GetUtcNow();
        currentOwner.MembershipRole = ChatMembershipRole.Administrator;
        newOwner.MembershipRole = ChatMembershipRole.Owner;
        db.TouchRowVersion(conversation);
        db.Add(MembershipEvent(conversationId, actor.EmployeeId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-CONVERSATION");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        await PublishMembershipChangedAsync(conversationId, actor.EmployeeId, now);
        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<ChatMessageDto>> EditAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        EditChatMessageCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || command.ExpectedVersion == Guid.Empty)
        {
            return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-EDIT");
        }

        var editor = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (editor is null)
        {
            return NotFound<ChatMessageDto>();
        }

        var message = await db.Set<ChatMessageEntity>()
            .Include(entity => entity.Attachments)
            .Include(entity => entity.Reactions)
            .Include(entity => entity.Mentions)
            .SingleOrDefaultAsync(entity => entity.Id == messageId && entity.ConversationId == conversationId, cancellationToken);
        if (message is null)
        {
            return NotFound<ChatMessageDto>();
        }

        if (message.SenderEmployeeId != actor.EmployeeId || message.DeletedAt is not null)
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-MESSAGE-AUTHOR-ONLY");
        }

        if (message.RowVersion != command.ExpectedVersion)
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-STALE-MESSAGE");
        }

        var now = timeProvider.GetUtcNow();
        if (!ChatMessageRules.MayEditOrDelete(
                new ChatParticipant(actor.EmployeeId),
                new ChatParticipant(message.SenderEmployeeId),
                message.CreatedAt,
                now))
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-EDIT-WINDOW-EXPIRED");
        }

        try
        {
            message.Body = ChatMessageRules.NormalizeBody(command.Body, message.Attachments.Count > 0);
        }
        catch (ArgumentException)
        {
            return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-MESSAGE");
        }

        message.EditedAt = now;
        db.Add(MessageEvent(conversationId, message.Id, "message.updated", message.Sequence, actor.EmployeeId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-STALE-MESSAGE");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-RETRY");
        }

        var replies = await ResolveRepliesAsync([message], editor.VisibleFromSequence, cancellationToken);
        var dto = ToMessageDto(message, replies);
        await eventPublisher.PublishAsync(
            new ChatRealtimeEvent(
                conversationId,
                "message.updated",
                message.Sequence,
                dto,
                actor.EmployeeId,
                now,
                ReplyRedaction: RedactionFor(dto, replies)),
            CancellationToken.None);
        return ChatOperationResult<ChatMessageDto>.Success(dto);
    }

    public async Task<ChatOperationResult<bool>> DeleteAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        Guid expectedVersion,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || expectedVersion == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-DELETE");
        }

        if (await ActiveMembershipAsync(actor, conversationId, cancellationToken) is null)
        {
            return NotFound<bool>();
        }

        var message = await db.Set<ChatMessageEntity>()
            .Include(entity => entity.Attachments)
            .SingleOrDefaultAsync(entity => entity.Id == messageId && entity.ConversationId == conversationId, cancellationToken);
        if (message is null)
        {
            return NotFound<bool>();
        }

        if (message.SenderEmployeeId != actor.EmployeeId)
        {
            return Conflict<bool>("ASQ-CHAT-MESSAGE-AUTHOR-ONLY");
        }

        if (message.RowVersion != expectedVersion || message.DeletedAt is not null)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-MESSAGE");
        }

        var now = timeProvider.GetUtcNow();
        if (!ChatMessageRules.MayEditOrDelete(
                new ChatParticipant(actor.EmployeeId),
                new ChatParticipant(message.SenderEmployeeId),
                message.CreatedAt,
                now))
        {
            return Conflict<bool>("ASQ-CHAT-DELETE-WINDOW-EXPIRED");
        }

        message.DeletedAt = now;
        message.Body = null;
        // Retire the attachments in the same SaveChanges (one transaction) so the reconciler, which only purges
        // attachments that carry a deleted_at, removes their bytes instead of leaving them on disk forever.
        foreach (var attachment in message.Attachments.Where(attachment => attachment.DeletedAt is null))
        {
            attachment.DeletedAt = now;
        }

        db.Add(MessageEvent(conversationId, message.Id, "message.deleted", message.Sequence, actor.EmployeeId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-MESSAGE");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        await eventPublisher.PublishAsync(
            new ChatRealtimeEvent(
                conversationId,
                "message.deleted",
                message.Sequence,
                null,
                actor.EmployeeId,
                now),
            CancellationToken.None);
        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<ChatMessageDto>> SetMessagePinnedAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        bool pinned,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty || messageId == Guid.Empty)
        {
            return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-PIN");
        }

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (member is null)
        {
            return NotFound<ChatMessageDto>();
        }

        var message = await db.Set<ChatMessageEntity>()
            .Include(entity => entity.Attachments)
            .Include(entity => entity.Reactions)
            .Include(entity => entity.Mentions)
            .SingleOrDefaultAsync(entity => entity.Id == messageId && entity.ConversationId == conversationId, cancellationToken);
        if (message is null || message.Sequence < member.VisibleFromSequence)
        {
            return NotFound<ChatMessageDto>();
        }

        if (await db.Set<ChatMessageHiddenEntity>().AnyAsync(
                hidden => hidden.MessageId == messageId && hidden.EmployeeId == actor.EmployeeId,
                cancellationToken))
        {
            return NotFound<ChatMessageDto>();
        }

        if (message.DeletedAt is not null)
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-MESSAGE-DELETED");
        }

        var replies = await ResolveRepliesAsync([message], member.VisibleFromSequence, cancellationToken);
        if ((message.PinnedAt is not null) == pinned)
        {
            return ChatOperationResult<ChatMessageDto>.Success(ToMessageDto(message, replies));
        }

        var now = timeProvider.GetUtcNow();
        message.PinnedAt = pinned ? now : null;
        message.PinnedByEmployeeId = pinned ? actor.EmployeeId : null;
        db.Add(MessageEvent(conversationId, message.Id, "message.updated", message.Sequence, actor.EmployeeId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-STALE-MESSAGE");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-RETRY");
        }

        var dto = ToMessageDto(message, replies);
        await eventPublisher.PublishAsync(
            new ChatRealtimeEvent(
                conversationId,
                "message.updated",
                message.Sequence,
                dto,
                actor.EmployeeId,
                now,
                ReplyRedaction: RedactionFor(dto, replies)),
            CancellationToken.None);
        return ChatOperationResult<ChatMessageDto>.Success(dto);
    }

    /// <summary>Loads a group with its members and checks the caller may manage it (Owner or Administrator).</summary>
    private async Task<(ChatConversationEntity? Conversation, ChatConversationMemberEntity? Actor, ChatOperationResult<bool>? Failure)> LoadManagedGroupAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return (null, null, Validation<bool>("ASQ-CHAT-INVALID-GROUP"));
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        var actorMember = conversation?.Members.SingleOrDefault(current =>
            current.EmployeeId == actor.EmployeeId && current.LeftAt == null);
        if (conversation is null || actorMember is null)
        {
            return (null, null, NotFound<bool>());
        }

        if (conversation.ConversationType != ChatConversationType.Group)
        {
            return (null, null, Conflict<bool>("ASQ-CHAT-DIRECT-IMMUTABLE"));
        }

        if (actorMember.MembershipRole is not (ChatMembershipRole.Owner or ChatMembershipRole.Administrator))
        {
            return (null, null, Conflict<bool>("ASQ-CHAT-MEMBERSHIP-MANAGEMENT-FORBIDDEN"));
        }

        return (conversation, actorMember, null);
    }

    /// <summary>Saves a group-wide change and tells every member's client to re-read the conversation.</summary>
    private async Task<ChatOperationResult<bool>> SaveGroupChangeAsync(
        ChatConversationEntity conversation,
        ChatActor actor,
        CancellationToken cancellationToken)
    {
        db.TouchRowVersion(conversation);
        var now = timeProvider.GetUtcNow();
        db.Add(MembershipEvent(conversation.Id, actor.EmployeeId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-CONVERSATION");
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        await PublishMembershipChangedAsync(conversation.Id, actor.EmployeeId, now);
        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<bool>> UpdateGroupDetailsAsync(
        ChatActor actor,
        Guid conversationId,
        UpdateChatGroupDetailsCommand command,
        CancellationToken cancellationToken)
    {
        string title;
        string? description;
        try
        {
            title = ChatConversationRules.NormalizeGroupTitle(command.Title);
            description = ChatConversationRules.NormalizeDescription(command.Description);
        }
        catch (ArgumentException)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-GROUP");
        }

        var (conversation, _, failure) = await LoadManagedGroupAsync(actor, conversationId, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        if (conversation!.Title == title && conversation.Description == description)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        conversation.Title = title;
        conversation.Description = description;
        return await SaveGroupChangeAsync(conversation, actor, cancellationToken);
    }

    public async Task<ChatOperationResult<bool>> SetGroupPictureAsync(
        ChatActor actor,
        Guid conversationId,
        byte[] content,
        CancellationToken cancellationToken)
    {
        if (content is null || content.Length == 0 || content.Length > ChatPicturePolicy.MaxBytes)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-PICTURE");
        }

        var (conversation, _, failure) = await LoadManagedGroupAsync(actor, conversationId, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        // Never trust the raw upload: it is re-decoded, cropped/resized and re-encoded from its actual pixel
        // data before anything is stored, regardless of the client's declared type, dimensions or compression.
        var processed = await avatarImageProcessor.ProcessAsync(content, cancellationToken);
        if (!processed.Succeeded)
        {
            return processed.Error switch
            {
                ChatAvatarProcessingError.TooLarge => Validation<bool>("ASQ-CHAT-PICTURE-TOO-LARGE"),
                ChatAvatarProcessingError.UnsupportedFormat => Validation<bool>("ASQ-CHAT-PICTURE-UNSUPPORTED-FORMAT"),
                ChatAvatarProcessingError.Unavailable => DependencyUnavailable<bool>("ASQ-CHAT-PICTURE-PROCESSING-UNAVAILABLE"),
                _ => Validation<bool>("ASQ-CHAT-INVALID-PICTURE"),
            };
        }

        var now = timeProvider.GetUtcNow();
        var picture = await db.Set<ChatConversationPictureEntity>()
            .SingleOrDefaultAsync(entity => entity.ConversationId == conversationId, cancellationToken);
        if (picture is null)
        {
            picture = new ChatConversationPictureEntity { ConversationId = conversationId };
            db.Add(picture);
        }

        picture.ContentType = processed.Output!.ContentType;
        picture.Content = processed.Output.Content;
        picture.UpdatedAt = now;
        picture.UpdatedByEmployeeId = actor.EmployeeId;
        picture.RemovedAt = null;
        conversation!.PictureUpdatedAt = now;
        return await SaveGroupChangeAsync(conversation, actor, cancellationToken);
    }

    public async Task<ChatOperationResult<bool>> RemoveGroupPictureAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var (conversation, _, failure) = await LoadManagedGroupAsync(actor, conversationId, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        var picture = await db.Set<ChatConversationPictureEntity>()
            .SingleOrDefaultAsync(entity => entity.ConversationId == conversationId, cancellationToken);
        if (conversation!.PictureUpdatedAt is null)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        if (picture is not null)
        {
            // Business records are never hard-deleted: keep the row, drop the image.
            picture.Content = [];
            picture.RemovedAt = timeProvider.GetUtcNow();
        }

        conversation!.PictureUpdatedAt = null;
        return await SaveGroupChangeAsync(conversation, actor, cancellationToken);
    }

    public async Task<ChatOperationResult<ChatPictureDto>> OpenGroupPictureAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<ChatPictureDto>("ASQ-CHAT-INVALID-GROUP");
        }

        if (await ActiveMembershipAsync(actor, conversationId, cancellationToken) is null)
        {
            return NotFound<ChatPictureDto>();
        }

        var picture = await db.Set<ChatConversationPictureEntity>()
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.ConversationId == conversationId, cancellationToken);
        return picture is null || picture.RemovedAt is not null
            ? NotFound<ChatPictureDto>()
            : ChatOperationResult<ChatPictureDto>.Success(new ChatPictureDto(picture.ContentType, picture.Content, picture.UpdatedAt));
    }

    public async Task<ChatOperationResult<bool>> SetNicknameAsync(
        ChatActor actor,
        Guid conversationId,
        Guid targetEmployeeId,
        SetChatNicknameCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty || targetEmployeeId == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-NICKNAME");
        }

        string? nickname;
        try
        {
            nickname = ChatConversationRules.NormalizeNickname(command.Nickname);
        }
        catch (ArgumentException)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-NICKNAME");
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        var actorMember = conversation?.Members.SingleOrDefault(current =>
            current.EmployeeId == actor.EmployeeId && current.LeftAt == null);
        var target = conversation?.Members.SingleOrDefault(current =>
            current.EmployeeId == targetEmployeeId && current.LeftAt == null);
        if (conversation is null || actorMember is null || target is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ConversationType == ChatConversationType.Direct)
        {
            // Private to the caller, and only about the other person.
            if (target.EmployeeId == actor.EmployeeId)
            {
                return Validation<bool>("ASQ-CHAT-INVALID-NICKNAME");
            }

            if (actorMember.PartnerNickname == nickname)
            {
                return ChatOperationResult<bool>.Success(true);
            }

            actorMember.PartnerNickname = nickname;
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (IsRetryableTransactionFailure(exception))
            {
                return Conflict<bool>("ASQ-CHAT-RETRY");
            }

            return ChatOperationResult<bool>.Success(true);
        }

        // Groups: shared by everyone in the group. A member names themself; owners and administrators name anyone.
        var mayName = target.EmployeeId == actor.EmployeeId
            || actorMember.MembershipRole is ChatMembershipRole.Owner or ChatMembershipRole.Administrator;
        if (!mayName)
        {
            return Conflict<bool>("ASQ-CHAT-MEMBERSHIP-MANAGEMENT-FORBIDDEN");
        }

        if (target.GroupNickname == nickname)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        target.GroupNickname = nickname;
        return await SaveGroupChangeAsync(conversation, actor, cancellationToken);
    }

    public async Task<ChatOperationResult<bool>> SetMutedAsync(
        ChatActor actor,
        Guid conversationId,
        bool muted,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-MUTE");
        }

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (member is null)
        {
            return NotFound<bool>();
        }

        if ((member.MutedAt is not null) == muted)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        member.MutedAt = muted ? timeProvider.GetUtcNow() : null;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<bool>> MarkDeliveredAsync(
        ChatActor actor,
        Guid conversationId,
        MarkChatDeliveredCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty || command.Sequence < 0)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-DELIVERY");
        }

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (member is null)
        {
            return NotFound<bool>();
        }

        var latest = await LatestSequenceAsync(conversationId, cancellationToken);
        if (command.Sequence > latest)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-DELIVERY");
        }

        if (command.Sequence <= member.LastDeliveredSequence)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        try
        {
            var updated = await db.Set<ChatConversationMemberEntity>()
                .Where(candidate => candidate.Id == member.Id
                    && candidate.LeftAt == null
                    && candidate.LastDeliveredSequence < command.Sequence)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(candidate => candidate.LastDeliveredSequence, command.Sequence),
                    cancellationToken);
            if (updated == 0)
            {
                return ChatOperationResult<bool>.Success(true);
            }
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        // Not persisted (like typing): a client that misses it reads the cursor again with the conversation list.
        await eventPublisher.PublishAsync(
            new ChatRealtimeEvent(
                conversationId,
                "delivery.updated",
                command.Sequence,
                null,
                actor.EmployeeId,
                timeProvider.GetUtcNow()),
            CancellationToken.None);
        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<IReadOnlyList<ChatMutualGroupDto>>> ListMutualGroupsAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<IReadOnlyList<ChatMutualGroupDto>>("ASQ-CHAT-INVALID-GROUP");
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .AsNoTracking()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        if (conversation is null
            || !conversation.Members.Any(member => member.EmployeeId == actor.EmployeeId && member.LeftAt == null))
        {
            return NotFound<IReadOnlyList<ChatMutualGroupDto>>();
        }

        if (conversation.ConversationType != ChatConversationType.Direct)
        {
            return ChatOperationResult<IReadOnlyList<ChatMutualGroupDto>>.Success([]);
        }

        var otherId = conversation.Members
            .Where(member => member.EmployeeId != actor.EmployeeId && member.LeftAt == null)
            .Select(member => member.EmployeeId)
            .SingleOrDefault();
        if (otherId == Guid.Empty)
        {
            return ChatOperationResult<IReadOnlyList<ChatMutualGroupDto>>.Success([]);
        }

        var groups = await db.Set<ChatConversationEntity>()
            .AsNoTracking()
            .Where(candidate => candidate.ConversationType == ChatConversationType.Group
                && candidate.Members.Any(member => member.EmployeeId == actor.EmployeeId && member.LeftAt == null)
                && candidate.Members.Any(member => member.EmployeeId == otherId && member.LeftAt == null))
            .OrderBy(candidate => candidate.Title)
            .Select(candidate => new ChatMutualGroupDto(
                candidate.Id,
                candidate.Title,
                candidate.PictureUpdatedAt,
                candidate.Members.Count(member => member.LeftAt == null)))
            .ToListAsync(cancellationToken);
        return ChatOperationResult<IReadOnlyList<ChatMutualGroupDto>>.Success(groups);
    }

    public async Task<ChatOperationResult<ChatMessageSearchResultDto>> SearchMessagesAsync(
        ChatActor actor,
        SearchChatMessagesQuery query,
        CancellationToken cancellationToken)
    {
        var text = query.Text?.Trim() ?? string.Empty;
        if (!ValidActor(actor)
            || text.Length is < 1 or > 200
            || query.Page < 1
            || query.PageSize is < 1 or > 100
            || (query.SentFrom is not null && query.SentTo is not null && query.SentFrom > query.SentTo))
        {
            return Validation<ChatMessageSearchResultDto>("ASQ-CHAT-INVALID-SEARCH");
        }

        // Which of the caller's own memberships to search: one conversation (must be an active member of it) or
        // every conversation they are currently an active member of.
        var myMemberships = db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .Where(member => member.EmployeeId == actor.EmployeeId && member.LeftAt == null);
        if (query.ConversationId is { } conversationId)
        {
            if (!await myMemberships.AnyAsync(member => member.ConversationId == conversationId, cancellationToken))
            {
                return NotFound<ChatMessageSearchResultDto>();
            }

            myMemberships = myMemberships.Where(member => member.ConversationId == conversationId);
        }

        var pattern = $"%{EscapeLikePattern(text)}%";
        // An EXISTS subquery, not a join: a join against the caller's memberships can multiply a message's rows if
        // EF's translation does not collapse it to the expected one-row-per-conversation shape.
        var matches = db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .Where(message => myMemberships.Any(member =>
                    member.ConversationId == message.ConversationId
                    && message.Sequence >= member.VisibleFromSequence)
                && message.DeletedAt == null
                && message.Body != null
                && EF.Functions.ILike(message.Body, pattern, "\\")
                && !db.Set<ChatMessageHiddenEntity>().Any(hidden =>
                    hidden.MessageId == message.Id && hidden.EmployeeId == actor.EmployeeId)
                && (query.SenderEmployeeId == null || message.SenderEmployeeId == query.SenderEmployeeId)
                && (query.SentFrom == null || message.CreatedAt >= query.SentFrom)
                && (query.SentTo == null || message.CreatedAt <= query.SentTo)
                && (query.HasAttachment != true || message.Attachments.Any(attachment => attachment.DeletedAt == null)));

        var totalCount = await matches.CountAsync(cancellationToken);
        var pageIds = await matches
            .OrderByDescending(message => message.CreatedAt)
            .ThenByDescending(message => message.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(message => message.Id)
            .ToListAsync(cancellationToken);

        var pageMessages = await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .Include(message => message.Attachments)
            .Include(message => message.Reactions)
            .Include(message => message.Mentions)
            .Where(message => pageIds.Contains(message.Id))
            .ToListAsync(cancellationToken);
        var byId = pageMessages.ToDictionary(message => message.Id);
        var ordered = pageIds.Select(id => byId[id]).ToList();

        var conversationIds = ordered.Select(message => message.ConversationId).Distinct().ToArray();
        var conversationSummaries = await db.Set<ChatConversationEntity>()
            .AsNoTracking()
            .Include(entity => entity.Members)
            .Where(entity => conversationIds.Contains(entity.Id))
            .ToDictionaryAsync(entity => entity.Id, cancellationToken);

        // Only the participants who are visible to the caller from the same visibility point as the search itself.
        var myVisibility = await myMemberships
            .Select(member => new { member.ConversationId, member.VisibleFromSequence })
            .ToDictionaryAsync(member => member.ConversationId, cancellationToken);

        var replies = await ResolveRepliesAsync(
            ordered,
            ordered.Count == 0 ? 0 : ordered.Min(message => myVisibility.GetValueOrDefault(message.ConversationId)?.VisibleFromSequence ?? 0),
            cancellationToken);

        var items = ordered
            .Select(message =>
            {
                var conversation = conversationSummaries[message.ConversationId];
                var viewer = conversation.Members.SingleOrDefault(
                    member => member.EmployeeId == actor.EmployeeId && member.LeftAt == null);
                var participants = conversation.Members
                    .Where(member => member.LeftAt == null)
                    .OrderBy(member => member.DisplayNameSnapshot)
                    .ThenBy(member => member.EmployeeId)
                    .Select(member => new ChatConversationParticipantDto(
                        member.EmployeeId,
                        member.DisplayNameSnapshot,
                        member.MembershipRole,
                        member.LastReadSequence,
                        member.LastDeliveredSequence,
                        NicknameFor(conversation, viewer, member)))
                    .ToArray();
                return new ChatMessageSearchHitDto(
                    new ChatSearchConversationDto(conversation.Id, conversation.ConversationType, conversation.Title, participants),
                    ToMessageDto(message, replies));
            })
            .ToArray();

        var totalPages = totalCount == 0 ? 0 : (totalCount + query.PageSize - 1) / query.PageSize;
        return ChatOperationResult<ChatMessageSearchResultDto>.Success(
            new ChatMessageSearchResultDto(items, query.Page, query.PageSize, totalCount, totalPages));
    }

    public async Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListPinnedMessagesAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<IReadOnlyList<ChatMessageDto>>("ASQ-CHAT-INVALID-PIN");
        }

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (member is null)
        {
            return NotFound<IReadOnlyList<ChatMessageDto>>();
        }

        var messages = await db.Set<ChatMessageEntity>()
            .Include(message => message.Attachments)
            .Include(message => message.Reactions)
            .Include(message => message.Mentions)
            .AsNoTracking()
            .Where(message => message.ConversationId == conversationId
                && message.PinnedAt != null
                && message.DeletedAt == null
                && message.Sequence >= member.VisibleFromSequence
                && !db.Set<ChatMessageHiddenEntity>().Any(hidden =>
                    hidden.MessageId == message.Id && hidden.EmployeeId == actor.EmployeeId))
            .OrderByDescending(message => message.PinnedAt)
            .Take(100)
            .ToListAsync(cancellationToken);
        var replies = await ResolveRepliesAsync(messages, member.VisibleFromSequence, cancellationToken);
        return ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Success(
            messages.Select(message => ToMessageDto(message, replies)).ToArray());
    }

    public async Task<ChatOperationResult<bool>> HideMessageForMemberAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty || messageId == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-DELETE");
        }

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (member is null)
        {
            return NotFound<bool>();
        }

        var visible = await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .AnyAsync(
                entity => entity.Id == messageId
                    && entity.ConversationId == conversationId
                    && entity.Sequence >= member.VisibleFromSequence,
                cancellationToken);
        if (!visible)
        {
            return NotFound<bool>();
        }

        var alreadyHidden = await db.Set<ChatMessageHiddenEntity>().AnyAsync(
            hidden => hidden.MessageId == messageId && hidden.EmployeeId == actor.EmployeeId,
            cancellationToken);
        if (alreadyHidden)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        db.Add(new ChatMessageHiddenEntity
        {
            MessageId = messageId,
            EmployeeId = actor.EmployeeId,
            HiddenAt = timeProvider.GetUtcNow(),
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException || IsRetryableTransactionFailure(exception))
        {
            // A concurrent request may have hidden it first: the end state is then the same.
            var nowHidden = await db.Set<ChatMessageHiddenEntity>().AsNoTracking().AnyAsync(
                hidden => hidden.MessageId == messageId && hidden.EmployeeId == actor.EmployeeId,
                CancellationToken.None);
            return nowHidden ? ChatOperationResult<bool>.Success(true) : Conflict<bool>("ASQ-CHAT-RETRY");
        }

        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<bool>> MarkReadAsync(
        ChatActor actor,
        Guid conversationId,
        MarkChatReadCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || command.Sequence < 0)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-READ-CURSOR");
        }

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (member is null)
        {
            return NotFound<bool>();
        }

        var latest = await LatestSequenceAsync(conversationId, cancellationToken);
        if (command.Sequence > latest)
        {
            return Validation<bool>("ASQ-CHAT-READ-CURSOR-AHEAD");
        }

        var wasMarkedUnread = member.MarkedUnreadAt is not null;
        if (command.Sequence <= member.LastReadSequence)
        {
            // Re-acknowledging the current cursor (opening a chat that was already fully read) is how a
            // "mark as unread" flag on such a chat gets dismissed, since the cursor itself cannot advance.
            if (wasMarkedUnread && command.Sequence == member.LastReadSequence)
            {
                try
                {
                    await ClearMarkedUnreadAsync(member.Id, actor, conversationId, cancellationToken);
                }
                catch (Exception exception) when (IsRetryableTransactionFailure(exception))
                {
                    return Conflict<bool>("ASQ-CHAT-RETRY");
                }
            }

            return ChatOperationResult<bool>.Success(true);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Advancing the cursor also dismisses the member's "mark as unread" flag, atomically.
            var updated = await db.Set<ChatConversationMemberEntity>()
                .Where(candidate => candidate.Id == member.Id
                    && candidate.LeftAt == null
                    && candidate.LastReadSequence < command.Sequence)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(candidate => candidate.LastReadSequence, command.Sequence)
                        .SetProperty(
                            candidate => candidate.LastDeliveredSequence,
                            candidate => Math.Max(candidate.LastDeliveredSequence, command.Sequence))
                        .SetProperty(candidate => candidate.MarkedUnreadAt, (DateTimeOffset?)null),
                    cancellationToken);
            if (updated == 0)
            {
                await transaction.CommitAsync(cancellationToken);
                return ChatOperationResult<bool>.Success(true);
            }

            var now = timeProvider.GetUtcNow();
            db.Add(MessageEvent(conversationId, null, "read.updated", command.Sequence, actor.EmployeeId, now));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await eventPublisher.PublishAsync(
                new ChatRealtimeEvent(
                    conversationId,
                    "read.updated",
                    command.Sequence,
                    null,
                    actor.EmployeeId,
                    now),
                CancellationToken.None);
            if (wasMarkedUnread)
            {
                await PublishUnreadChangedAsync(conversationId, actor.EmployeeId, isMarkedUnread: false, now);
            }
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        return ChatOperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Sets the member's own "unread" flag (a display flag, not a cursor rewind: <c>last_read_sequence</c> is never
    /// touched, because other members see that cursor as the read receipt). Idempotent.
    /// </summary>
    public async Task<ChatOperationResult<bool>> MarkUnreadAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-UNREAD");
        }

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        // A chat the member deleted for themselves is not in their list, so there is nothing to mark.
        if (member is null || member.DeletedAt is not null)
        {
            return NotFound<bool>();
        }

        if (member.MarkedUnreadAt is not null)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        var now = timeProvider.GetUtcNow();
        try
        {
            var updated = await db.Set<ChatConversationMemberEntity>()
                .Where(candidate => candidate.Id == member.Id
                    && candidate.LeftAt == null
                    && candidate.MarkedUnreadAt == null)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(candidate => candidate.MarkedUnreadAt, (DateTimeOffset?)now),
                    cancellationToken);
            if (updated == 0)
            {
                return ChatOperationResult<bool>.Success(true);
            }
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        await PublishUnreadChangedAsync(conversationId, actor.EmployeeId, isMarkedUnread: true, now);
        return ChatOperationResult<bool>.Success(true);
    }

    /// <summary>
    /// "Delete chat from me": hides the conversation and clears its history for this member only, who stays a member
    /// (leaving a group is a separate operation). History is cleared with the same <c>visible_from_*</c> gates that
    /// already hide history from late joiners, so a cleared chat behaves like "joined just now". Every value only ever
    /// moves up (<c>GREATEST</c>). Idempotent.
    /// </summary>
    public async Task<ChatOperationResult<bool>> DeleteConversationForMemberAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-DELETE-CHAT");
        }

        try
        {
            // Serializable, like SendAsync: a message committing while this runs either lands before the
            // boundary read below (and is cleared) or forces one side to retry.
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);
            var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
            if (member is null)
            {
                return NotFound<bool>();
            }

            if (member.DeletedAt is not null)
            {
                return ChatOperationResult<bool>.Success(true);
            }

            var latestSequence = await LatestSequenceAsync(conversationId, cancellationToken);
            var latestEventPosition = await db.Set<ChatMessageEventEntity>()
                .Where(eventEntity => eventEntity.ConversationId == conversationId)
                .Select(eventEntity => (long?)eventEntity.Position)
                .MaxAsync(cancellationToken) ?? 0;
            var visibleFromSequence = latestSequence + 1;
            var visibleFromEventPosition = latestEventPosition + 1;
            var now = timeProvider.GetUtcNow();
            await db.Set<ChatConversationMemberEntity>()
                .Where(candidate => candidate.Id == member.Id && candidate.LeftAt == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(candidate => candidate.DeletedAt, (DateTimeOffset?)now)
                        .SetProperty(candidate => candidate.MarkedUnreadAt, (DateTimeOffset?)null)
                        .SetProperty(
                            candidate => candidate.VisibleFromSequence,
                            candidate => Math.Max(candidate.VisibleFromSequence, visibleFromSequence))
                        .SetProperty(
                            candidate => candidate.VisibleFromEventPosition,
                            candidate => Math.Max(candidate.VisibleFromEventPosition, visibleFromEventPosition))
                        .SetProperty(
                            candidate => candidate.LastReadSequence,
                            candidate => Math.Max(candidate.LastReadSequence, latestSequence)),
                    cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (IsRetryableTransactionFailure(exception))
        {
            return Conflict<bool>("ASQ-CHAT-RETRY");
        }

        return ChatOperationResult<bool>.Success(true);
    }

    private async Task ClearMarkedUnreadAsync(
        Guid memberId,
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var cleared = await db.Set<ChatConversationMemberEntity>()
            .Where(candidate => candidate.Id == memberId && candidate.MarkedUnreadAt != null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(candidate => candidate.MarkedUnreadAt, (DateTimeOffset?)null),
                cancellationToken);
        if (cleared > 0)
        {
            await PublishUnreadChangedAsync(
                conversationId,
                actor.EmployeeId,
                isMarkedUnread: false,
                timeProvider.GetUtcNow());
        }
    }

    private ValueTask PublishUnreadChangedAsync(
        Guid conversationId,
        Guid employeeId,
        bool isMarkedUnread,
        DateTimeOffset occurredAt) =>
        eventPublisher.PublishUnreadChangedAsync(
            new ChatUnreadChanged(conversationId, employeeId, isMarkedUnread, occurredAt),
            CancellationToken.None);

    private IQueryable<ChatConversationEntity> DirectQuery(ChatParticipant first, ChatParticipant second) =>
        db.Set<ChatConversationEntity>().Where(entity =>
            entity.ConversationType == ChatConversationType.Direct
            && entity.DirectFirstEmployeeId == first.EmployeeId
            && entity.DirectSecondEmployeeId == second.EmployeeId);

    private Task<ChatConversationMemberEntity?> ActiveMembershipAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken) =>
        db.Set<ChatConversationMemberEntity>()
            .SingleOrDefaultAsync(member =>
                member.ConversationId == conversationId
                && member.EmployeeId == actor.EmployeeId
                && member.LeftAt == null,
                cancellationToken);

    private async Task<IReadOnlyList<ChatConversationMemberEntity>> ActiveParticipantsAsync(
        Guid conversationId,
        CancellationToken cancellationToken) =>
        await db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .Where(member => member.ConversationId == conversationId && member.LeftAt == null)
            .OrderBy(member => member.DisplayNameSnapshot)
            .ThenBy(member => member.EmployeeId)
            .ToListAsync(cancellationToken);

    private async Task<ChatConversationDto> ToConversationDtoAsync(
        ChatConversationEntity entity,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var membership = entity.Members.FirstOrDefault(member =>
            member.EmployeeId == employeeId && member.LeftAt == null);
        var participants = await ActiveParticipantsAsync(entity.Id, cancellationToken);
        var latest = await LatestMessageAsync(entity.Id, membership?.VisibleFromSequence ?? 0, cancellationToken);
        var unread = membership is null
            ? 0
            : await db.Set<ChatMessageEntity>().CountAsync(message =>
                message.ConversationId == entity.Id
                && message.Sequence > membership.LastReadSequence
                && message.Sequence >= membership.VisibleFromSequence
                && message.DeletedAt == null
                && message.SenderEmployeeId != employeeId,
                cancellationToken);
        var deactivated = await DeactivatedAmongAsync(participants.Select(member => member.EmployeeId), cancellationToken);
        return ToConversationDto(entity, membership, latest, unread, participants, deactivated);
    }

    /// <summary>Which of these people have a deactivated account (they stay in their chats; clients mark them).</summary>
    private async Task<IReadOnlySet<Guid>> DeactivatedAmongAsync(
        IEnumerable<Guid> employeeIds,
        CancellationToken cancellationToken)
    {
        var ids = employeeIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new HashSet<Guid>();
        }

        var found = await db.Set<Employee>()
            .AsNoTracking()
            .Where(employee => ids.Contains(employee.Id) && employee.EmploymentStatus == EmploymentStatus.Deactivated)
            .Select(employee => employee.Id)
            .ToListAsync(cancellationToken);
        return found.ToHashSet();
    }


    private async Task<ChatMessageEntity?> LatestMessageAsync(
        Guid conversationId,
        long visibleFromSequence,
        CancellationToken cancellationToken) =>
        await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .Include(message => message.Attachments)
            .Include(message => message.Reactions)
            .Where(message => message.ConversationId == conversationId
                && message.Sequence >= visibleFromSequence)
            .OrderByDescending(message => message.Sequence)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<long> LatestSequenceAsync(Guid conversationId, CancellationToken cancellationToken) =>
        await db.Set<ChatMessageEntity>()
            .Where(message => message.ConversationId == conversationId)
            .Select(message => (long?)message.Sequence)
            .MaxAsync(cancellationToken) ?? 0;

    private static ChatConversationDto ToConversationDto(
        ChatConversationEntity entity,
        ChatConversationMemberEntity? membership,
        ChatMessageEntity? latestMessage,
        long unreadCount,
        IReadOnlyList<ChatConversationMemberEntity> participantMembers,
        IReadOnlySet<Guid>? deactivated = null) =>
        new(
            entity.Id,
            entity.ConversationType,
            entity.Title,
            membership?.MembershipRole ?? ChatMembershipRole.Member,
            membership?.LastReadSequence ?? 0,
            latestMessage?.Sequence ?? 0,
            unreadCount,
            latestMessage is null ? null : ToLastMessageDto(latestMessage),
            participantMembers
                .Select(member => new ChatConversationParticipantDto(
                    member.EmployeeId,
                    member.DisplayNameSnapshot,
                    member.MembershipRole,
                    member.LastReadSequence,
                    member.LastDeliveredSequence,
                    NicknameFor(entity, membership, member),
                    deactivated?.Contains(member.EmployeeId) == true))
                .ToArray(),
            membership?.ArchivedAt is not null,
            membership?.MarkedUnreadAt is not null,
            unreadCount > 0 || membership?.MarkedUnreadAt is not null,
            entity.ConversationType == ChatConversationType.Group ? entity.Description : null,
            entity.ConversationType == ChatConversationType.Group ? entity.PictureUpdatedAt : null,
            membership?.MutedAt is not null);

    /// <summary>
    /// The nickname the viewer should see for a participant: a group's shared nickname, or, in a direct chat, the viewer's
    /// own private nickname for the other person (never the other person's nickname for the viewer).
    /// </summary>
    private static string EscapeLikePattern(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private static string? NicknameFor(
        ChatConversationEntity conversation,
        ChatConversationMemberEntity? viewer,
        ChatConversationMemberEntity participant) =>
        conversation.ConversationType == ChatConversationType.Group
            ? participant.GroupNickname
            : viewer is not null && participant.EmployeeId != viewer.EmployeeId ? viewer.PartnerNickname : null;

    private static ChatConversationMemberEntity Member(
        Guid conversationId,
        ChatParticipant participant,
        string displayName,
        ChatMembershipRole role,
        Guid addedByEmployeeId,
        DateTimeOffset joinedAt,
        long visibleFromSequence) =>
        new()
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            EmployeeId = participant.EmployeeId,
            DisplayNameSnapshot = displayName,
            MembershipRole = role,
            AddedByEmployeeId = addedByEmployeeId,
            JoinedAt = joinedAt,
            LeftAt = null,
            VisibleFromSequence = visibleFromSequence,
            VisibleFromEventPosition = 0,
            LastReadSequence = Math.Max(0, visibleFromSequence - 1),
            CreatedAt = joinedAt,
        };

    private static ChatMessageEventEntity MessageEvent(
        Guid conversationId,
        Guid? messageId,
        string eventType,
        long sequence,
        Guid actorEmployeeId,
        DateTimeOffset createdAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            MessageId = messageId,
            EventType = eventType,
            Sequence = sequence,
            ActorEmployeeId = actorEmployeeId,
            CreatedAt = createdAt,
        };

    private static ChatMessageEventEntity MembershipEvent(
        Guid conversationId,
        Guid actorEmployeeId,
        DateTimeOffset createdAt) =>
        MessageEvent(conversationId, null, "conversation.membershipChanged", 0, actorEmployeeId, createdAt);

    private ValueTask PublishMembershipChangedAsync(
        Guid conversationId,
        Guid actorEmployeeId,
        DateTimeOffset occurredAt,
        Guid? alsoIncludeEmployeeId = null) =>
        eventPublisher.PublishAsync(
            new ChatRealtimeEvent(
                conversationId,
                "conversation.membershipChanged",
                0,
                null,
                actorEmployeeId,
                occurredAt,
                alsoIncludeEmployeeId),
            CancellationToken.None);

    private static ChatEventDto ToEventDto(
        ChatMessageEventEntity eventEntity,
        IReadOnlyDictionary<Guid, ResolvedReply> replies) =>
        new(
            eventEntity.Position,
            eventEntity.Id,
            eventEntity.ConversationId,
            eventEntity.EventType,
            eventEntity.Sequence,
            eventEntity.Message is null ? null : ToMessageDto(eventEntity.Message, replies),
            eventEntity.ActorEmployeeId,
            eventEntity.CreatedAt);

    /// <summary>A reply's quote as one reader sees it, plus where the quoted message sits (for live-push redaction).</summary>
    private sealed record ResolvedReply(ChatReplyToDto Quote, long TargetSequence);

    private static ChatReplyToDto RedactedReply(Guid messageId) =>
        new(messageId, null, null, null, HasAttachments: false, IsDeleted: false, IsRedacted: true);

    /// <summary>
    /// Resolves the quotes of every reply in <paramref name="messages"/> for ONE reader with a single query (never one
    /// per message). Quotes are read live, so a deleted original shows as deleted, and an original the reader cannot see
    /// (they joined after it) becomes a redacted stub that leaks no sender, name, body or attachment information.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, ResolvedReply>> ResolveRepliesAsync(
        IEnumerable<ChatMessageEntity> messages,
        long viewerVisibleFromSequence,
        CancellationToken cancellationToken)
    {
        var replies = messages
            .Where(message => message.ReplyToMessageId is not null && message.DeletedAt is null)
            .ToArray();
        if (replies.Length == 0)
        {
            return new Dictionary<Guid, ResolvedReply>();
        }

        var targetIds = replies.Select(message => message.ReplyToMessageId!.Value).Distinct().ToArray();
        var targets = await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .Where(target => targetIds.Contains(target.Id))
            .Select(target => new
            {
                target.Id,
                target.ConversationId,
                target.Sequence,
                target.SenderEmployeeId,
                target.SenderDisplayNameSnapshot,
                IsDeleted = target.DeletedAt != null,
                Preview = target.DeletedAt != null || target.Body == null
                    ? null
                    : target.Body.Substring(0, ChatReplyRules.PreviewLength),
                HasAttachments = target.DeletedAt == null && target.Attachments.Any(attachment => attachment.DeletedAt == null),
            })
            .ToDictionaryAsync(target => target.Id, cancellationToken);

        var resolved = new Dictionary<Guid, ResolvedReply>(replies.Length);
        foreach (var reply in replies)
        {
            var targetId = reply.ReplyToMessageId!.Value;
            if (!targets.TryGetValue(targetId, out var target)
                || target.ConversationId != reply.ConversationId
                || target.Sequence < viewerVisibleFromSequence)
            {
                // Fail closed: anything that is not clearly visible to this reader is a stub.
                resolved[reply.Id] = new ResolvedReply(
                    RedactedReply(targetId),
                    target is not null && target.ConversationId == reply.ConversationId ? target.Sequence : long.MaxValue);
                continue;
            }

            resolved[reply.Id] = new ResolvedReply(
                new ChatReplyToDto(
                    target.Id,
                    new ChatParticipant(target.SenderEmployeeId),
                    target.SenderDisplayNameSnapshot,
                    target.Preview,
                    target.HasAttachments,
                    target.IsDeleted),
                target.Sequence);
        }

        return resolved;
    }

    /// <summary>
    /// A live event goes to every member with one payload, but a quote is per reader. When the quoted message is not
    /// visible to some of the recipients, the publisher sends them this variant with the quote redacted.
    /// </summary>
    private static ChatReplyRedaction? RedactionFor(ChatMessageDto dto, IReadOnlyDictionary<Guid, ResolvedReply> replies) =>
        replies.TryGetValue(dto.Id, out var resolved)
            ? new ChatReplyRedaction(
                resolved.TargetSequence,
                dto with { ReplyTo = RedactedReply(resolved.Quote.MessageId) })
            : null;

    private static ChatMessageDto ToMessageDto(
        ChatMessageEntity message,
        IReadOnlyDictionary<Guid, ResolvedReply>? replies = null) =>
        new(
            message.Id,
            message.ConversationId,
            message.Sequence,
            new ChatParticipant(message.SenderEmployeeId),
            message.SenderDisplayNameSnapshot,
            message.DeletedAt is null ? message.Body : null,
            message.CreatedAt,
            message.EditedAt,
            message.DeletedAt,
            message.RowVersion,
            message.DeletedAt is null
                ? message.Attachments.Select(attachment => attachment.Id).ToArray()
                : [],
            message.DeletedAt is null
                ? message.Attachments
                    .OrderBy(attachment => attachment.CreatedAt)
                    .ThenBy(attachment => attachment.Id)
                    .Select(attachment => new ChatAttachmentSummaryDto(
                        attachment.Id,
                        attachment.OriginalNameSnapshot,
                        attachment.ValidatedContentType,
                        attachment.SizeBytes))
                    .ToArray()
                : [],
            message.DeletedAt is null ? ChatReactionSummaries.From(message.Reactions) : [],
            // A deleted message shows no quote. If a reply was not resolved, it is redacted rather than omitted.
            message.DeletedAt is not null || message.ReplyToMessageId is null
                ? null
                : replies is not null && replies.TryGetValue(message.Id, out var resolved)
                    ? resolved.Quote
                    : RedactedReply(message.ReplyToMessageId.Value),
            message.DeletedAt is null ? message.PinnedAt : null,
            message.DeletedAt is null ? message.PinnedByEmployeeId : null,
            message.DeletedAt is null
                ? message.Mentions.Select(mention => mention.EmployeeId).ToArray()
                : []);

    private static ChatConversationLastMessageDto ToLastMessageDto(ChatMessageEntity message) =>
        new(
            message.Id,
            message.Sequence,
            new ChatParticipant(message.SenderEmployeeId),
            message.SenderDisplayNameSnapshot,
            message.DeletedAt is null ? message.Body : null,
            message.CreatedAt,
            message.EditedAt,
            message.DeletedAt,
            message.DeletedAt is null
                ? message.Attachments.Select(attachment => attachment.Id).ToArray()
                : []);

    private static bool ValidActor(ChatActor actor) =>
        actor.EmployeeId != Guid.Empty
        && !string.IsNullOrWhiteSpace(actor.DisplayName)
        && actor.DisplayName.Length <= 200
        && !actor.DisplayName.Any(char.IsControl);

    private static bool IsUuidV4(Guid value)
    {
        var text = value.ToString("N");
        return text[12] == '4' && text[16] is '8' or '9' or 'a' or 'b';
    }

    private static bool IsUniqueViolation(Exception exception) =>
        HasSqlState(exception, UniqueViolation);

    private static bool IsRetryableTransactionFailure(Exception exception) =>
        HasSqlState(exception, SerializationFailure)
        || HasSqlState(exception, DeadlockDetected);

    private static bool HasSqlState(Exception exception, string sqlState)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres && postgres.SqlState == sqlState)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when removing one more active member would leave the group under its minimum.</summary>
    private static bool WouldDropBelowMinimum(ChatConversationEntity conversation) =>
        conversation.Members.Count(member => member.LeftAt == null) - 1
            < ChatConversationRules.MinimumActiveGroupMembers;

    private static ChatOperationResult<T> Validation<T>(string code) =>
        ChatOperationResult<T>.Failure(ChatOperationStatus.Validation, code);

    private static ChatOperationResult<T> NotFound<T>() =>
        ChatOperationResult<T>.Failure(ChatOperationStatus.NotFound, "ASQ-CHAT-NOT-FOUND");

    private static ChatOperationResult<T> Conflict<T>(string code) =>
        ChatOperationResult<T>.Failure(ChatOperationStatus.Conflict, code);

    private static ChatOperationResult<T> DependencyUnavailable<T>(string code) =>
        ChatOperationResult<T>.Failure(ChatOperationStatus.DependencyUnavailable, code);

    // Chat email is opt-in. Every enqueue site skips when there is no address, so returning null here
    // is the single switch that keeps Chat in-app only by default.
    private Task<string?> FindWorkEmailAsync(Guid employeeId, CancellationToken cancellationToken) =>
        !notificationOptions.Value.EmailEnabled
            ? Task.FromResult<string?>(null)
            : FindWorkEmailCoreAsync(employeeId, cancellationToken);

    private Task<string?> FindWorkEmailCoreAsync(Guid employeeId, CancellationToken cancellationToken) =>
        db.Set<Employee>()
            .AsNoTracking()
            .Where(e => e.Id == employeeId)
            .Select(e => (string?)e.WorkEmail)
            .FirstOrDefaultAsync(cancellationToken);

    private static string PreviewBody(string? body, int max = 200) =>
        body is null ? string.Empty
        : body.Length <= max ? body
        : body[..max];
}
