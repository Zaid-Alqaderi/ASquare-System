using A.Square.InternalSystem.Authorization;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace A.Square.InternalSystem.Chat.Api;

[ApiController]
[Route("api/internal/v1/chat")]
[Authorize(Policy = InternalCapabilities.ChatUse)]
[EnableRateLimiting(ChatRateLimitingPolicyNames.Operation)]
public sealed class ChatController(
    IChatRepository repository,
    IChatAttachmentService attachmentService,
    ICurrentActorAccessor actorAccessor) : ControllerBase
{
    [HttpGet("conversations")]
    public async Task<ActionResult<IReadOnlyList<ChatConversationDto>>> ListConversations(
        [FromQuery] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.ListForMemberAsync(actor, includeArchived, cancellationToken);
        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpPut("conversations/{conversationId:guid}/archive")]
    public async Task<IActionResult> ArchiveConversation(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.ArchiveAsync(actor, conversationId, cancellationToken);
        return result.Succeeded
            ? NoContent()
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpPut("conversations/{conversationId:guid}/unarchive")]
    public async Task<IActionResult> UnarchiveConversation(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.UnarchiveAsync(actor, conversationId, cancellationToken);
        return result.Succeeded
            ? NoContent()
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpPost("direct-conversations")]
    public async Task<ActionResult<ChatConversationDto>> CreateDirect(
        [FromBody] CreateDirectConversationCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.CreateDirectAsync(actor, command.OtherParticipant, cancellationToken);
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
        }

        return CreatedAtAction(nameof(ListMessages), new { conversationId = result.Value!.Id }, result.Value);
    }

    [HttpPost("group-conversations")]
    public async Task<ActionResult<ChatConversationDto>> CreateGroup(
        [FromBody] CreateGroupConversationCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.CreateGroupAsync(actor, command, cancellationToken);
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
        }

        return CreatedAtAction(nameof(ListMessages), new { conversationId = result.Value!.Id }, result.Value);
    }

    [HttpGet("conversations/{conversationId:guid}/messages")]
    public async Task<ActionResult<IReadOnlyList<ChatMessageDto>>> ListMessages(
        Guid conversationId,
        [FromQuery] long? beforeSequence = null,
        [FromQuery] long? afterSequence = null,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100) return BadRequest();
        if (beforeSequence is <= 0 || afterSequence is <= 0 || (beforeSequence is not null && afterSequence is not null))
        {
            return BadRequest();
        }
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.ListMessagesAsync(actor, conversationId, beforeSequence, afterSequence, limit, cancellationToken);
        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpPost("conversations/{conversationId:guid}/messages")]
    [EnableRateLimiting(ChatRateLimitingPolicyNames.Message)]
    public async Task<ActionResult<ChatMessageDto>> SendMessage(
        Guid conversationId,
        [FromBody] SendChatMessageCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.SendAsync(actor, conversationId, command, cancellationToken);
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
        }

        return CreatedAtAction(nameof(ListMessages), new { conversationId }, result.Value);
    }

    [HttpPost("conversations/{conversationId:guid}/members")]
    public async Task<IActionResult> AddMember(
        Guid conversationId,
        [FromBody] AddChatMemberCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.AddMemberAsync(actor, conversationId, command, cancellationToken);
        return result.Succeeded
            ? NoContent()
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpPut("conversations/{conversationId:guid}/members/{employeeId:guid}/role")]
    public async Task<IActionResult> ChangeMemberRole(
        Guid conversationId,
        Guid employeeId,
        [FromBody] ChangeChatMemberRoleCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.ChangeMemberRoleAsync(
            actor,
            conversationId,
            new ChatParticipant(employeeId),
            command,
            cancellationToken);
        return result.Succeeded
            ? NoContent()
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpDelete("conversations/{conversationId:guid}/members/{employeeId:guid}")]
    public async Task<IActionResult> RemoveMember(
        Guid conversationId,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.RemoveMemberAsync(
            actor,
            conversationId,
            new ChatParticipant(employeeId),
            cancellationToken);
        return result.Succeeded
            ? NoContent()
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpPost("conversations/{conversationId:guid}/ownership")]
    public async Task<IActionResult> TransferOwnership(
        Guid conversationId,
        [FromBody] TransferChatOwnershipCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.TransferOwnershipAsync(actor, conversationId, command, cancellationToken);
        return result.Succeeded
            ? NoContent()
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpPut("conversations/{conversationId:guid}/messages/{messageId:guid}")]
    public async Task<ActionResult<ChatMessageDto>> EditMessage(
        Guid conversationId,
        Guid messageId,
        [FromBody] EditChatMessageCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.EditAsync(actor, conversationId, messageId, command, cancellationToken);
        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpDelete("conversations/{conversationId:guid}/messages/{messageId:guid}")]
    public async Task<IActionResult> DeleteMessage(
        Guid conversationId,
        Guid messageId,
        [FromQuery] long expectedVersion,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.DeleteAsync(actor, conversationId, messageId, expectedVersion, cancellationToken);
        return result.Succeeded
            ? NoContent()
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpPut("conversations/{conversationId:guid}/read")]
    public async Task<IActionResult> MarkRead(
        Guid conversationId,
        [FromBody] MarkChatReadCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.MarkReadAsync(actor, conversationId, command, cancellationToken);
        return result.Succeeded
            ? NoContent()
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    [HttpPost("conversations/{conversationId:guid}/attachments")]
    [EnableRateLimiting(ChatRateLimitingPolicyNames.Attachment)]
    public async Task<ActionResult<ChatAttachmentReference>> UploadAttachment(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();

        var upload = new ChatAttachmentUpload(
            Request.Body,
            Request.Headers["X-ASQ-File-Name"].FirstOrDefault(),
            Request.ContentType,
            Request.ContentLength);
        var result = await attachmentService.UploadAsync(actor, conversationId, upload, cancellationToken);
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
        }

        return CreatedAtAction(
            nameof(DownloadAttachment),
            new { conversationId, attachmentId = result.Value!.AttachmentId },
            result.Value);
    }

    [HttpGet("conversations/{conversationId:guid}/attachments/{attachmentId:guid}")]
    public async Task<IActionResult> DownloadAttachment(
        Guid conversationId,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await attachmentService.DownloadAsync(actor, conversationId, attachmentId, cancellationToken);
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
        }

        Response.Headers.CacheControl = "no-store";
        Response.Headers.ContentDisposition = $"attachment; filename=\"{result.Value!.DownloadName.Replace("\"", string.Empty, StringComparison.Ordinal)}\"";
        return File(result.Value.Content, result.Value.ContentType, enableRangeProcessing: false);
    }

    private async Task<ChatActor?> ActorAsync(CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetCurrentAsync(cancellationToken);
        return actor is null
            ? null
            : new ChatActor(actor.EmployeeId, actor.DisplayNameSnapshot ?? "Internal user");
    }

    private static int StatusFor(ChatOperationStatus status) => status switch
    {
        ChatOperationStatus.NotFound => StatusCodes.Status404NotFound,
        ChatOperationStatus.Validation => StatusCodes.Status400BadRequest,
        ChatOperationStatus.Conflict => StatusCodes.Status409Conflict,
        ChatOperationStatus.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}
