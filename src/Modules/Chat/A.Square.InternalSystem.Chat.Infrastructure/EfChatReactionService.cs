using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal static class ChatReactionSummaries
{
    /// <summary>Groups reactions by type (most used first, then alphabetical) with who left each.</summary>
    public static IReadOnlyList<ChatReactionSummaryDto> From(IEnumerable<ChatMessageReactionEntity> reactions) =>
        reactions
            .Where(reaction => reaction.RemovedAt is null)
            .GroupBy(reaction => reaction.Reaction, StringComparer.Ordinal)
            .Select(group => new ChatReactionSummaryDto(
                group.Key,
                group.Count(),
                group.OrderBy(reaction => reaction.CreatedAt).Select(reaction => reaction.EmployeeId).ToArray()))
            .OrderByDescending(summary => summary.Count)
            .ThenBy(summary => summary.Reaction, StringComparer.Ordinal)
            .ToArray();
}

/// <summary>
/// Reactions to a message: one per person, set or replaced with <see cref="SetAsync"/> and cleared with
/// <see cref="RemoveAsync"/>. Only active members can react, only to messages they can see, never to deleted ones.
/// The result (and the live push) is the message's complete current summary.
/// </summary>
internal sealed class EfChatReactionService(
    IInternalSystemDbSession db,
    TimeProvider timeProvider,
    IChatEventPublisher publisher) : IChatReactionService
{
    public Task<ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>> SetAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        string reaction,
        CancellationToken cancellationToken) =>
        ChatReactionRules.IsAllowed(reaction)
            ? ApplyAsync(actor, conversationId, messageId, reaction, cancellationToken)
            : Task.FromResult(Fail(ChatOperationStatus.Validation, "ASQ-CHAT-INVALID-REACTION"));

    public Task<ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>> RemoveAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken) =>
        ApplyAsync(actor, conversationId, messageId, null, cancellationToken);

    private async Task<ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>> ApplyAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        string? reaction,
        CancellationToken cancellationToken)
    {
        if (actor.EmployeeId == Guid.Empty || conversationId == Guid.Empty || messageId == Guid.Empty)
        {
            return Fail(ChatOperationStatus.Validation, "ASQ-CHAT-INVALID-REACTION");
        }

        var member = await db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.ConversationId == conversationId
                && candidate.EmployeeId == actor.EmployeeId
                && candidate.LeftAt == null, cancellationToken);
        if (member is null)
        {
            return Fail(ChatOperationStatus.NotFound, "ASQ-CHAT-NOT-FOUND");
        }

        var message = await db.Set<ChatMessageEntity>()
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == messageId
                && candidate.ConversationId == conversationId
                && candidate.Sequence >= member.VisibleFromSequence, cancellationToken);
        if (message is null)
        {
            return Fail(ChatOperationStatus.NotFound, "ASQ-CHAT-NOT-FOUND");
        }

        if (message.DeletedAt is not null)
        {
            return Fail(ChatOperationStatus.Conflict, "ASQ-CHAT-MESSAGE-DELETED");
        }

        var now = timeProvider.GetUtcNow();
        try
        {
            var existing = await db.Set<ChatMessageReactionEntity>()
                .SingleOrDefaultAsync(candidate => candidate.MessageId == messageId
                    && candidate.EmployeeId == actor.EmployeeId, cancellationToken);
            if (reaction is null)
            {
                if (existing is { RemovedAt: null })
                {
                    existing.RemovedAt = now;
                }
            }
            else if (existing is null)
            {
                db.Add(new ChatMessageReactionEntity
                {
                    Id = Guid.NewGuid(),
                    MessageId = messageId,
                    ConversationId = conversationId,
                    EmployeeId = actor.EmployeeId,
                    Reaction = reaction,
                    CreatedAt = now,
                });
            }
            else if (existing.RemovedAt is not null
                || !string.Equals(existing.Reaction, reaction, StringComparison.Ordinal))
            {
                // Replace, or bring back a reaction that had been cleared.
                existing.Reaction = reaction;
                existing.CreatedAt = now;
                existing.RemovedAt = null;
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two reactions from the same person raced: the caller can simply try again.
            return Fail(ChatOperationStatus.Conflict, "ASQ-CHAT-RETRY");
        }

        var summary = ChatReactionSummaries.From(
            await db.Set<ChatMessageReactionEntity>()
                .AsNoTracking()
                .Where(candidate => candidate.MessageId == messageId && candidate.RemovedAt == null)
                .ToListAsync(cancellationToken));
        await publisher.PublishReactionsAsync(
            new ChatReactionsChanged(conversationId, messageId, message.Sequence, summary, actor.EmployeeId, now),
            CancellationToken.None);
        return ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>.Success(summary);
    }

    private static ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>> Fail(
        ChatOperationStatus status,
        string code) =>
        ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>.Failure(status, code);
}
