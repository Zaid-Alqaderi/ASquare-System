using System.Data;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal sealed class EfChatRepository(
    IInternalSystemDbSession db,
    IChatParticipantDirectory participantDirectory,
    IChatAttachmentReferenceResolver attachmentResolver,
    TimeProvider timeProvider,
    IChatEventPublisher eventPublisher) : IChatRepository
{
    private const string UniqueViolation = "23505";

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
                && (includeArchived || member.Conversation.ArchivedAt == null))
            .OrderByDescending(member => member.Conversation.CreatedAt)
            .ThenBy(member => member.Conversation.Id)
            .ToListAsync(cancellationToken);

        var result = new List<ChatConversationDto>(memberships.Count);
        foreach (var membership in memberships)
        {
            var participants = await ActiveParticipantsAsync(membership.ConversationId, cancellationToken);
            var latest = await LatestMessageAsync(
                membership.ConversationId,
                membership.VisibleFromSequence,
                cancellationToken);
            var unread = await db.Set<ChatMessageEntity>().CountAsync(message =>
                message.ConversationId == membership.ConversationId
                && message.Sequence > membership.LastReadSequence
                && message.Sequence >= membership.VisibleFromSequence
                && message.DeletedAt == null,
                cancellationToken);
            result.Add(ToConversationDto(membership.Conversation, membership, latest, unread, participants));
        }

        return ChatOperationResult<IReadOnlyList<ChatConversationDto>>.Success(result);
    }

    public async Task<ChatOperationResult<bool>> ArchiveAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-ARCHIVE");
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        var membership = conversation?.Members.SingleOrDefault(member =>
            member.EmployeeId == actor.EmployeeId && member.LeftAt == null);
        if (conversation is null || membership is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ArchivedAt is null)
        {
            conversation.ArchivedAt = timeProvider.GetUtcNow();
            await db.SaveChangesAsync(cancellationToken);
        }

        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<bool>> UnarchiveAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-ARCHIVE");
        }

        var conversation = await db.Set<ChatConversationEntity>()
            .Include(entity => entity.Members)
            .SingleOrDefaultAsync(entity => entity.Id == conversationId, cancellationToken);
        var membership = conversation?.Members.SingleOrDefault(member =>
            member.EmployeeId == actor.EmployeeId && member.LeftAt == null);
        if (conversation is null || membership is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ArchivedAt is not null)
        {
            conversation.ArchivedAt = null;
            await db.SaveChangesAsync(cancellationToken);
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
                RowVersion = 0,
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

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return ChatOperationResult<ChatConversationDto>.Success(
                    await ToConversationDtoAsync(conversation, actor.EmployeeId, cancellationToken));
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
            var actorParticipant = new ChatParticipant(actor.EmployeeId);
            var participants = ChatConversationRules.DistinctMembers(
                (command.InitialMembers ?? []).Append(actorParticipant));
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
                CreatedByEmployeeId = actor.EmployeeId,
                CreatedAt = now,
                RowVersion = 0,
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

            db.Add(conversation);
            await db.SaveChangesAsync(cancellationToken);
            return ChatOperationResult<ChatConversationDto>.Success(
                await ToConversationDtoAsync(conversation, actor.EmployeeId, cancellationToken));
        }
        catch (ArgumentException)
        {
            return Validation<ChatConversationDto>("ASQ-CHAT-INVALID-GROUP");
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
                .SingleOrDefaultAsync(entity => entity.Id == conversationId && entity.ArchivedAt == null, cancellationToken);
            var membership = conversation?.Members.SingleOrDefault(member =>
                member.EmployeeId == actor.EmployeeId && member.LeftAt == null);
            if (conversation is null || membership is null)
            {
                return NotFound<ChatMessageDto>();
            }

            var existing = await db.Set<ChatMessageEntity>()
                .Include(message => message.Attachments)
                .SingleOrDefaultAsync(message =>
                    message.ConversationId == conversationId
                    && message.SenderEmployeeId == actor.EmployeeId
                    && message.ClientMessageId == command.ClientMessageId,
                    cancellationToken);
            if (existing is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return ChatOperationResult<ChatMessageDto>.Success(ToMessageDto(existing));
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
                Body = body,
                CreatedAt = now,
                RowVersion = 0,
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
            db.Add(MessageEvent(conversationId, message.Id, "message.created", message.Sequence, actor.EmployeeId, now));
            conversation.RowVersion++;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            var dto = ToMessageDto(message);
            await eventPublisher.PublishAsync(
                new ChatRealtimeEvent(conversationId, "message.created", dto, actor.EmployeeId, now),
                CancellationToken.None);
            return ChatOperationResult<ChatMessageDto>.Success(dto);
        }
        catch (ArgumentException)
        {
            return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-MESSAGE");
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            db.ChangeTracker.Clear();
            var replay = await db.Set<ChatMessageEntity>()
                .Include(message => message.Attachments)
                .AsNoTracking()
                .SingleOrDefaultAsync(message =>
                    message.ConversationId == conversationId
                    && message.SenderEmployeeId == actor.EmployeeId
                    && message.ClientMessageId == command.ClientMessageId,
                    cancellationToken);
            return replay is null
                ? Conflict<ChatMessageDto>("ASQ-CHAT-MESSAGE-RACE")
                : ChatOperationResult<ChatMessageDto>.Success(ToMessageDto(replay));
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
            .AsNoTracking()
            .Where(message => message.ConversationId == conversationId
                && message.Sequence >= member.VisibleFromSequence);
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
        return ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Success(
            messages.Select(ToMessageDto).ToArray());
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
            .SingleOrDefaultAsync(entity => entity.Id == conversationId && entity.ArchivedAt == null, cancellationToken);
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
        db.Add(Member(
            conversationId,
            command.Member,
            active.DisplayName,
            ChatMembershipRole.Member,
            actor.EmployeeId,
            now,
            visibleFrom));

        conversation.RowVersion++;
        db.Add(MembershipEvent(conversationId, actor.EmployeeId, now));
        await db.SaveChangesAsync(cancellationToken);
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
            .SingleOrDefaultAsync(entity => entity.Id == conversationId && entity.ArchivedAt == null, cancellationToken);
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
        conversation.RowVersion++;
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
            .SingleOrDefaultAsync(entity => entity.Id == conversationId && entity.ArchivedAt == null, cancellationToken);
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

        var now = timeProvider.GetUtcNow();
        target.LeftAt = now;
        conversation.RowVersion++;
        db.Add(MembershipEvent(conversationId, actor.EmployeeId, now));
        await db.SaveChangesAsync(cancellationToken);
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
            .SingleOrDefaultAsync(entity => entity.Id == conversationId && entity.ArchivedAt == null, cancellationToken);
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
        conversation.RowVersion++;
        db.Add(MembershipEvent(conversationId, actor.EmployeeId, now));
        await db.SaveChangesAsync(cancellationToken);
        return ChatOperationResult<bool>.Success(true);
    }

    public async Task<ChatOperationResult<ChatMessageDto>> EditAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        EditChatMessageCommand command,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || command.ExpectedVersion < 0)
        {
            return Validation<ChatMessageDto>("ASQ-CHAT-INVALID-EDIT");
        }

        if (await ActiveMembershipAsync(actor, conversationId, cancellationToken) is null)
        {
            return NotFound<ChatMessageDto>();
        }

        var message = await db.Set<ChatMessageEntity>()
            .Include(entity => entity.Attachments)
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
        message.RowVersion++;
        db.Add(MessageEvent(conversationId, message.Id, "message.updated", message.Sequence, actor.EmployeeId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-STALE-MESSAGE");
        }

        var dto = ToMessageDto(message);
        await eventPublisher.PublishAsync(
            new ChatRealtimeEvent(conversationId, "message.updated", dto, actor.EmployeeId, now),
            CancellationToken.None);
        return ChatOperationResult<ChatMessageDto>.Success(dto);
    }

    public async Task<ChatOperationResult<bool>> DeleteAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor) || expectedVersion < 0)
        {
            return Validation<bool>("ASQ-CHAT-INVALID-DELETE");
        }

        if (await ActiveMembershipAsync(actor, conversationId, cancellationToken) is null)
        {
            return NotFound<bool>();
        }

        var message = await db.Set<ChatMessageEntity>()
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
        message.RowVersion++;
        db.Add(MessageEvent(conversationId, message.Id, "message.deleted", message.Sequence, actor.EmployeeId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-MESSAGE");
        }

        await eventPublisher.PublishAsync(
            new ChatRealtimeEvent(conversationId, "message.deleted", null, actor.EmployeeId, now),
            CancellationToken.None);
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

        if (command.Sequence <= member.LastReadSequence)
        {
            return ChatOperationResult<bool>.Success(true);
        }

        member.LastReadSequence = command.Sequence;
        var now = timeProvider.GetUtcNow();
        db.Add(MessageEvent(conversationId, null, "read.updated", command.Sequence, actor.EmployeeId, now));
        await db.SaveChangesAsync(cancellationToken);
        return ChatOperationResult<bool>.Success(true);
    }

    private IQueryable<ChatConversationEntity> DirectQuery(ChatParticipant first, ChatParticipant second) =>
        db.Set<ChatConversationEntity>().Where(entity =>
            entity.ArchivedAt == null
            && entity.ConversationType == ChatConversationType.Direct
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
                && member.LeftAt == null
                && member.Conversation.ArchivedAt == null,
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
                && message.DeletedAt == null,
                cancellationToken);
        return ToConversationDto(entity, membership, latest, unread, participants);
    }

    private async Task<ChatMessageEntity?> LatestMessageAsync(
        Guid conversationId,
        long visibleFromSequence,
        CancellationToken cancellationToken) =>
        await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .Include(message => message.Attachments)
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
        IReadOnlyList<ChatConversationMemberEntity> participantMembers) =>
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
                    member.MembershipRole))
                .ToArray(),
            entity.ArchivedAt is not null);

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

    private static ChatMessageDto ToMessageDto(ChatMessageEntity message) =>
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

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: UniqueViolation };

    private static ChatOperationResult<T> Validation<T>(string code) =>
        ChatOperationResult<T>.Failure(ChatOperationStatus.Validation, code);

    private static ChatOperationResult<T> NotFound<T>() =>
        ChatOperationResult<T>.Failure(ChatOperationStatus.NotFound, "ASQ-CHAT-NOT-FOUND");

    private static ChatOperationResult<T> Conflict<T>(string code) =>
        ChatOperationResult<T>.Failure(ChatOperationStatus.Conflict, code);

    private static ChatOperationResult<T> DependencyUnavailable<T>(string code) =>
        ChatOperationResult<T>.Failure(ChatOperationStatus.DependencyUnavailable, code);
}
