using System.Data;
using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Modules.Chat.Domain;
using A.Square.InternalApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

internal sealed class EfChatRepository(
    InternalSystemDbContext db,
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
            if (conversation is null)
            {
                return NotFound<ChatConversationDto>();
            }

            return ChatOperationResult<ChatConversationDto>.Success(
                await ToConversationDtoAsync(conversation, first, cancellationToken));
        }
        catch (ArgumentException)
        {
            return Validation<ChatConversationDto>("ASQ-CHAT-INVALID-PARTICIPANT");
        }
    }

    public async Task<ChatOperationResult<IReadOnlyList<ChatConversationDto>>> ListForMemberAsync(
        ChatActor actor,
        CancellationToken cancellationToken)
    {
        if (!ValidActor(actor))
        {
            return Validation<IReadOnlyList<ChatConversationDto>>("ASQ-CHAT-INVALID-ACTOR");
        }

        var memberships = await db.Set<ChatConversationMemberEntity>()
            .Include(member => member.Conversation)
            .AsNoTracking()
            .Where(member => member.TenantId == actor.TenantId
                && member.ObjectId == actor.ObjectId
                && member.IsActive
                && member.Conversation.IsActive)
            .OrderByDescending(member => member.Conversation.CreatedAt)
            .ThenBy(member => member.Conversation.Id)
            .ToListAsync(cancellationToken);

        var conversationIds = memberships.Select(member => member.ConversationId).ToArray();
        var participantsByConversation = (await db.Set<ChatConversationMemberEntity>()
                .AsNoTracking()
                .Where(member => conversationIds.Contains(member.ConversationId) && member.IsActive)
                .ToListAsync(cancellationToken))
            .GroupBy(member => member.ConversationId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<ChatConversationMemberEntity>)group.ToArray());
        var latestByConversation = await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .Include(message => message.Attachments)
            .Where(message => conversationIds.Contains(message.ConversationId)
                && !db.Set<ChatMessageEntity>().Any(newer =>
                    newer.ConversationId == message.ConversationId
                    && newer.Sequence > message.Sequence))
            .ToDictionaryAsync(message => message.ConversationId, cancellationToken);
        var unreadByConversation = await db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .Where(member => member.TenantId == actor.TenantId
                && member.ObjectId == actor.ObjectId
                && member.IsActive
                && conversationIds.Contains(member.ConversationId))
            .Select(member => new
            {
                member.ConversationId,
                UnreadCount = db.Set<ChatMessageEntity>().Count(message =>
                    message.ConversationId == member.ConversationId
                    && message.Sequence > member.LastReadSequence
                    && message.DeletedAt == null),
            })
            .ToDictionaryAsync(row => row.ConversationId, row => row.UnreadCount, cancellationToken);

        IReadOnlyList<ChatConversationDto> result = memberships
            .Select(member => ToConversationDto(
                member.Conversation,
                member,
                latestByConversation.GetValueOrDefault(member.ConversationId),
                unreadByConversation.GetValueOrDefault(member.ConversationId),
                participantsByConversation.GetValueOrDefault(member.ConversationId)))
            .ToArray();
        return ChatOperationResult<IReadOnlyList<ChatConversationDto>>.Success(result);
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
            var actorParticipant = new ChatParticipant(actor.TenantId, actor.ObjectId);
            var pair = ChatPairKey.Canonicalize(actorParticipant, other);
            var activeOther = await participantDirectory.FindActiveAsync(pair.First == actorParticipant ? pair.Second : pair.First, cancellationToken);
            if (activeOther is null)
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
                    await ToConversationDtoAsync(existing, actorParticipant, cancellationToken));
            }

            var now = timeProvider.GetUtcNow();
            var conversation = new ChatConversationEntity
            {
                Id = Guid.NewGuid(),
                ConversationType = ChatConversationType.Direct,
                CreatedByTenantId = actor.TenantId,
                CreatedByObjectId = actor.ObjectId,
                IsActive = true,
                CreatedAt = now,
                RowVersion = 0,
                DirectFirstTenantId = pair.First.TenantId,
                DirectFirstObjectId = pair.First.ObjectId,
                DirectSecondTenantId = pair.Second.TenantId,
                DirectSecondObjectId = pair.Second.ObjectId,
            };
            conversation.Members.Add(Member(conversation.Id, actorParticipant, actor.DisplayName, ChatMembershipRole.Member, now));
            conversation.Members.Add(Member(
                conversation.Id,
                activeOther.Participant,
                activeOther.DisplayName,
                ChatMembershipRole.Member,
                now));
            db.Add(conversation);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return ChatOperationResult<ChatConversationDto>.Success(
                    await ToConversationDtoAsync(conversation, actorParticipant, cancellationToken));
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
                        await ToConversationDtoAsync(winner, actorParticipant, cancellationToken));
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
            var actorParticipant = new ChatParticipant(actor.TenantId, actor.ObjectId);
            var participants = ChatConversationRules.DistinctMembers(
                (command.InitialMembers ?? []).Append(actorParticipant));
            var snapshots = new Dictionary<ChatParticipant, string>
            {
                [actorParticipant] = actor.DisplayName,
            };
            foreach (var participant in participants)
            {
                if (participant == actorParticipant)
                {
                    continue;
                }

                var active = await participantDirectory.FindActiveAsync(participant, cancellationToken);
                if (active is null)
                {
                    return NotFound<ChatConversationDto>();
                }

                snapshots[participant] = active.DisplayName;
            }

            var now = timeProvider.GetUtcNow();
            var conversation = new ChatConversationEntity
            {
                Id = Guid.NewGuid(),
                ConversationType = ChatConversationType.Group,
                Title = title,
                CreatedByTenantId = actor.TenantId,
                CreatedByObjectId = actor.ObjectId,
                OwnerTenantId = actor.TenantId,
                OwnerObjectId = actor.ObjectId,
                IsActive = true,
                CreatedAt = now,
                RowVersion = 0,
            };
            foreach (var participant in participants)
            {
                conversation.Members.Add(Member(
                    conversation.Id,
                    participant,
                    snapshots[participant],
                    participant == actorParticipant ? ChatMembershipRole.Owner : ChatMembershipRole.Member,
                    now));
            }

            db.Add(conversation);
            await db.SaveChangesAsync(cancellationToken);
            return ChatOperationResult<ChatConversationDto>.Success(
                await ToConversationDtoAsync(conversation, actorParticipant, cancellationToken));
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

            var attachmentReferences = Array.Empty<ChatAttachmentReference>();
            if (attachmentIds.Length > 0)
            {
                var resolved = await attachmentResolver.ResolveUsableAsync(
                    actor,
                    conversationId,
                    attachmentIds,
                    cancellationToken);
                if (resolved is null || resolved.Count != attachmentIds.Length
                    || resolved.Select(reference => reference.AttachmentId).ToHashSet().SetEquals(attachmentIds) is false)
                {
                    return DependencyUnavailable<ChatMessageDto>("ASQ-CHAT-ATTACHMENTS-UNAVAILABLE");
                }

                attachmentReferences = resolved.ToArray();
            }

            var body = ChatMessageRules.NormalizeBody(command.Body, attachmentIds.Length > 0);
            var actorParticipant = new ChatParticipant(actor.TenantId, actor.ObjectId);
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);
            var conversation = await db.Set<ChatConversationEntity>()
                .Include(entity => entity.Members)
                .SingleOrDefaultAsync(entity => entity.Id == conversationId && entity.IsActive, cancellationToken);
            if (conversation is null)
            {
                return NotFound<ChatMessageDto>();
            }

            var membership = conversation.Members.SingleOrDefault(member =>
                member.TenantId == actor.TenantId
                && member.ObjectId == actor.ObjectId
                && member.IsActive);
            if (membership is null)
            {
                return NotFound<ChatMessageDto>();
            }

            var existing = await db.Set<ChatMessageEntity>()
                .Include(message => message.Attachments)
                .SingleOrDefaultAsync(message =>
                    message.ConversationId == conversationId
                    && message.SenderTenantId == actor.TenantId
                    && message.SenderObjectId == actor.ObjectId
                    && message.ClientMessageId == command.ClientMessageId,
                    cancellationToken);
            if (existing is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return ChatOperationResult<ChatMessageDto>.Success(ToMessageDto(existing));
            }

            var latest = await db.Set<ChatMessageEntity>()
                .Where(message => message.ConversationId == conversationId)
                .Select(message => (long?)message.Sequence)
                .MaxAsync(cancellationToken) ?? 0;
            var now = timeProvider.GetUtcNow();
            var message = new ChatMessageEntity
            {
                Id = Guid.NewGuid(),
                ConversationId = conversationId,
                Sequence = latest + 1,
                SenderTenantId = actor.TenantId,
                SenderObjectId = actor.ObjectId,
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
                        && attachment.UploadedByTenantId == actor.TenantId
                        && attachment.UploadedByObjectId == actor.ObjectId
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
            db.Add(new ChatMessageEventEntity
            {
                Id = Guid.NewGuid(),
                ConversationId = conversationId,
                MessageId = message.Id,
                EventType = "message.created",
                Sequence = message.Sequence,
                ActorTenantId = actor.TenantId,
                ActorObjectId = actor.ObjectId,
                CreatedAt = now,
            });
            conversation.RowVersion++;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            var dto = ToMessageDto(message);
            await eventPublisher.PublishAsync(new ChatRealtimeEvent(conversationId, "message.created", dto, actor.TenantId, actor.ObjectId, now), CancellationToken.None);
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
                    && message.SenderTenantId == actor.TenantId
                    && message.SenderObjectId == actor.ObjectId
                    && message.ClientMessageId == command.ClientMessageId,
                    cancellationToken);
            return replay is null
                ? Conflict<ChatMessageDto>("ASQ-CHAT-MESSAGE-RACE")
                : ChatOperationResult<ChatMessageDto>.Success(ToMessageDto(replay));
        }
    }

    public async Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(
        ChatActor actor,
        Guid conversationId,
        long? beforeSequence,
        int limit,
        CancellationToken cancellationToken)
        => await ListMessagesAsync(actor, conversationId, beforeSequence, null, limit, cancellationToken);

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
            .Where(message => message.ConversationId == conversationId);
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
        IReadOnlyList<ChatMessageDto> result = messages
            .OrderBy(message => message.Sequence)
            .Select(ToMessageDto)
            .ToArray();
        return ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Success(result);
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
            .SingleOrDefaultAsync(entity => entity.Id == conversationId && entity.IsActive, cancellationToken);
        var actorMember = conversation?.Members.SingleOrDefault(member =>
            member.TenantId == actor.TenantId
            && member.ObjectId == actor.ObjectId
            && member.IsActive);
        if (conversation is null || actorMember is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ConversationType != ChatConversationType.Group
            || actorMember.MembershipRole is not (ChatMembershipRole.Owner or ChatMembershipRole.Admin))
        {
            return Conflict<bool>("ASQ-CHAT-MEMBERSHIP-MANAGEMENT-FORBIDDEN");
        }

        if (conversation.Members.Any(member =>
                member.TenantId == command.Member.TenantId && member.ObjectId == command.Member.ObjectId
                && member.IsActive))
        {
            return Conflict<bool>("ASQ-CHAT-MEMBER-ALREADY-ACTIVE");
        }

        var now = timeProvider.GetUtcNow();
        var existing = conversation.Members.SingleOrDefault(member =>
            member.TenantId == command.Member.TenantId && member.ObjectId == command.Member.ObjectId);
        if (existing is null)
        {
            conversation.Members.Add(Member(conversationId, command.Member, active.DisplayName, ChatMembershipRole.Member, now));
        }
        else
        {
            existing.DisplayNameSnapshot = active.DisplayName;
            existing.MembershipRole = ChatMembershipRole.Member;
            existing.JoinedAt = now;
            existing.LeftAt = null;
            existing.IsActive = true;
        }

        conversation.RowVersion++;
        db.Add(MembershipEvent(conversationId, actor, now));
        await db.SaveChangesAsync(cancellationToken);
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
            .SingleOrDefaultAsync(entity => entity.Id == conversationId && entity.IsActive, cancellationToken);
        var actorMember = conversation?.Members.SingleOrDefault(current =>
            current.TenantId == actor.TenantId
            && current.ObjectId == actor.ObjectId
            && current.IsActive);
        var target = conversation?.Members.SingleOrDefault(current =>
            current.TenantId == member.TenantId
            && current.ObjectId == member.ObjectId
            && current.IsActive);
        if (conversation is null || actorMember is null || target is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ConversationType != ChatConversationType.Group
            || actorMember.MembershipRole is not (ChatMembershipRole.Owner or ChatMembershipRole.Admin))
        {
            return Conflict<bool>("ASQ-CHAT-MEMBERSHIP-MANAGEMENT-FORBIDDEN");
        }

        if (target.MembershipRole == ChatMembershipRole.Owner)
        {
            return Conflict<bool>("ASQ-CHAT-OWNER-TRANSFER-REQUIRED");
        }

        var now = timeProvider.GetUtcNow();
        target.IsActive = false;
        target.LeftAt = now;
        conversation.RowVersion++;
        db.Add(MembershipEvent(conversationId, actor, now));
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
            .SingleOrDefaultAsync(entity => entity.Id == conversationId && entity.IsActive, cancellationToken);
        var currentOwner = conversation?.Members.SingleOrDefault(member =>
            member.TenantId == actor.TenantId
            && member.ObjectId == actor.ObjectId
            && member.IsActive
            && member.MembershipRole == ChatMembershipRole.Owner);
        var newOwner = conversation?.Members.SingleOrDefault(member =>
            member.TenantId == command.NewOwner.TenantId
            && member.ObjectId == command.NewOwner.ObjectId
            && member.IsActive);
        if (conversation is null || currentOwner is null || newOwner is null)
        {
            return NotFound<bool>();
        }

        if (conversation.ConversationType != ChatConversationType.Group)
        {
            return Conflict<bool>("ASQ-CHAT-DIRECT-IMMUTABLE");
        }

        var now = timeProvider.GetUtcNow();
        currentOwner.MembershipRole = ChatMembershipRole.Admin;
        newOwner.MembershipRole = ChatMembershipRole.Owner;
        conversation.OwnerTenantId = newOwner.TenantId;
        conversation.OwnerObjectId = newOwner.ObjectId;
        conversation.RowVersion++;
        db.Add(MembershipEvent(conversationId, actor, now));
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

        var member = await ActiveMembershipAsync(actor, conversationId, cancellationToken);
        if (member is null)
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

        var actorParticipant = new ChatParticipant(actor.TenantId, actor.ObjectId);
        if (message.SenderTenantId != actor.TenantId || message.SenderObjectId != actor.ObjectId
            || message.DeletedAt is not null)
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-MESSAGE-AUTHOR-ONLY");
        }

        if (message.RowVersion != command.ExpectedVersion)
        {
            return Conflict<ChatMessageDto>("ASQ-CHAT-STALE-MESSAGE");
        }

        var now = timeProvider.GetUtcNow();
        if (!ChatMessageRules.MayEditOrDelete(
                actorParticipant,
                new ChatParticipant(message.SenderTenantId, message.SenderObjectId),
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
        db.Add(new ChatMessageEventEntity
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            MessageId = message.Id,
            EventType = "message.updated",
            Sequence = message.Sequence,
            ActorTenantId = actor.TenantId,
            ActorObjectId = actor.ObjectId,
            CreatedAt = now,
        });
        await db.SaveChangesAsync(cancellationToken);
        var dto = ToMessageDto(message);
        await eventPublisher.PublishAsync(new ChatRealtimeEvent(conversationId, "message.updated", dto, actor.TenantId, actor.ObjectId, now), CancellationToken.None);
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

        if (message.SenderTenantId != actor.TenantId || message.SenderObjectId != actor.ObjectId)
        {
            return Conflict<bool>("ASQ-CHAT-MESSAGE-AUTHOR-ONLY");
        }

        if (message.RowVersion != expectedVersion || message.DeletedAt is not null)
        {
            return Conflict<bool>("ASQ-CHAT-STALE-MESSAGE");
        }

        var now = timeProvider.GetUtcNow();
        if (!ChatMessageRules.MayEditOrDelete(
                new ChatParticipant(actor.TenantId, actor.ObjectId),
                new ChatParticipant(message.SenderTenantId, message.SenderObjectId),
                message.CreatedAt,
                now))
        {
            return Conflict<bool>("ASQ-CHAT-DELETE-WINDOW-EXPIRED");
        }

        message.DeletedAt = now;
        message.Body = null;
        message.RowVersion++;
        db.Add(new ChatMessageEventEntity
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            MessageId = message.Id,
            EventType = "message.deleted",
            Sequence = message.Sequence,
            ActorTenantId = actor.TenantId,
            ActorObjectId = actor.ObjectId,
            CreatedAt = now,
        });
        await db.SaveChangesAsync(cancellationToken);
        await eventPublisher.PublishAsync(new ChatRealtimeEvent(conversationId, "message.deleted", null, actor.TenantId, actor.ObjectId, now), CancellationToken.None);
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

        var latest = await db.Set<ChatMessageEntity>()
            .Where(message => message.ConversationId == conversationId)
            .Select(message => (long?)message.Sequence)
            .MaxAsync(cancellationToken) ?? 0;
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
        db.Add(new ChatMessageEventEntity
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            EventType = "read.updated",
            Sequence = command.Sequence,
            ActorTenantId = actor.TenantId,
            ActorObjectId = actor.ObjectId,
            CreatedAt = now,
        });
        await db.SaveChangesAsync(cancellationToken);
        return ChatOperationResult<bool>.Success(true);
    }

    private IQueryable<ChatConversationEntity> DirectQuery(ChatParticipant first, ChatParticipant second) =>
        db.Set<ChatConversationEntity>().Where(entity =>
            entity.IsActive
            && entity.ConversationType == ChatConversationType.Direct
            && entity.DirectFirstTenantId == first.TenantId
            && entity.DirectFirstObjectId == first.ObjectId
            && entity.DirectSecondTenantId == second.TenantId
            && entity.DirectSecondObjectId == second.ObjectId);

    private async Task<ChatConversationMemberEntity?> ActiveMembershipAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken) =>
        await db.Set<ChatConversationMemberEntity>()
            .SingleOrDefaultAsync(member =>
                member.ConversationId == conversationId
                && member.TenantId == actor.TenantId
                && member.ObjectId == actor.ObjectId
                && member.IsActive
                && member.Conversation.IsActive,
                cancellationToken);

    private async Task<ChatConversationDto> ToConversationDtoAsync(
        ChatConversationEntity entity,
        ChatParticipant actor,
        CancellationToken cancellationToken)
    {
        var membership = entity.Members.FirstOrDefault(member =>
            member.TenantId == actor.TenantId && member.ObjectId == actor.ObjectId && member.IsActive);
        var latestMessage = await LatestMessageAsync(entity.Id, cancellationToken);
        var unreadCount = membership is null
            ? 0
            : await db.Set<ChatMessageEntity>().CountAsync(message =>
                message.ConversationId == entity.Id
                && message.Sequence > membership.LastReadSequence
                && message.DeletedAt == null,
                cancellationToken);
        return ToConversationDto(entity, membership, latestMessage, unreadCount);
    }

    private async Task<ChatMessageEntity?> LatestMessageAsync(
        Guid conversationId,
        CancellationToken cancellationToken) =>
        await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .Include(message => message.Attachments)
            .Where(message => message.ConversationId == conversationId
                && !db.Set<ChatMessageEntity>().Any(newer =>
                    newer.ConversationId == message.ConversationId
                    && newer.Sequence > message.Sequence))
            .SingleOrDefaultAsync(cancellationToken);

    private static ChatConversationDto ToConversationDto(
        ChatConversationEntity entity,
        ChatConversationMemberEntity? membership,
        ChatMessageEntity? latestMessage,
        long unreadCount,
        IReadOnlyList<ChatConversationMemberEntity>? participantMembers = null) =>
        new(
            entity.Id,
            entity.ConversationType,
            entity.Title,
            membership?.MembershipRole ?? ChatMembershipRole.Member,
            membership?.LastReadSequence ?? 0,
            latestMessage?.Sequence ?? 0,
            unreadCount,
            latestMessage is null ? null : ToLastMessageDto(latestMessage),
            (participantMembers ?? entity.Members.Where(member => member.IsActive))
                .Where(member => member.IsActive)
                .OrderBy(member => member.DisplayNameSnapshot)
                .ThenBy(member => member.TenantId)
                .ThenBy(member => member.ObjectId)
                .Select(member => new ChatConversationParticipantDto(
                    member.TenantId,
                    member.ObjectId,
                    member.DisplayNameSnapshot,
                    member.MembershipRole))
                .ToArray());

    private static ChatConversationMemberEntity Member(
        Guid conversationId,
        ChatParticipant participant,
        string displayName,
        ChatMembershipRole role,
        DateTimeOffset joinedAt) =>
        new()
        {
            ConversationId = conversationId,
            TenantId = participant.TenantId,
            ObjectId = participant.ObjectId,
            DisplayNameSnapshot = displayName,
            MembershipRole = role,
            JoinedAt = joinedAt,
            IsActive = true,
            LastReadSequence = 0,
        };

    private static ChatMessageEventEntity MembershipEvent(Guid conversationId, ChatActor actor, DateTimeOffset createdAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            EventType = "conversation.membershipChanged",
            Sequence = 0,
            ActorTenantId = actor.TenantId,
            ActorObjectId = actor.ObjectId,
            CreatedAt = createdAt,
        };

    private static ChatMessageDto ToMessageDto(ChatMessageEntity message) =>
        new(
            message.Id,
            message.ConversationId,
            message.Sequence,
            new ChatParticipant(message.SenderTenantId, message.SenderObjectId),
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
            new ChatParticipant(message.SenderTenantId, message.SenderObjectId),
            message.SenderDisplayNameSnapshot,
            message.DeletedAt is null ? message.Body : null,
            message.CreatedAt,
            message.EditedAt,
            message.DeletedAt,
            message.DeletedAt is null
                ? message.Attachments.Select(attachment => attachment.Id).ToArray()
                : []);

    private static bool ValidActor(ChatActor actor) =>
        actor.TenantId != Guid.Empty
        && actor.ObjectId != Guid.Empty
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
