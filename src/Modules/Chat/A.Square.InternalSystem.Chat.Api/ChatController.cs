using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace A.Square.InternalSystem.Chat.Api;

[ApiController]
[Route("api/internal/v1/chat")]
[Authorize(Policy = ChatAuthorization.Use)]
[EnableRateLimiting(ChatRateLimitingPolicyNames.Operation)]
public sealed class ChatController(
    IChatRepository repository,
    IChatAttachmentService attachmentService,
    IChatActorResolver actorResolver) : ControllerBase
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

    [HttpGet("conversations/{conversationId:guid}/events")]
    public async Task<ActionResult<ChatEventPageDto>> ListEvents(
        Guid conversationId,
        [FromQuery] long afterPosition = 0,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (afterPosition < 0 || limit is < 1 or > 100)
        {
            return BadRequest();
        }

        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.ListEventsAsync(
            actor,
            conversationId,
            afterPosition,
            limit,
            cancellationToken);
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

    [HttpPost("conversations/{conversationId:guid}/leave")]
    public async Task<IActionResult> Leave(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await repository.LeaveAsync(actor, conversationId, cancellationToken);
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

        var download = result.Value!;
        var contentType = ChatAttachmentDownloadHardening.SanitizeContentType(download.ContentType);
        var fileName = ChatAttachmentDownloadHardening.SanitizeFileName(download.DownloadName);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        Response.Headers.ContentDisposition = ChatAttachmentDownloadHardening.ContentDisposition(fileName);
        return File(download.Content, contentType, enableRangeProcessing: false);
    }

    private async Task<ChatActor?> ActorAsync(CancellationToken cancellationToken) =>
        await actorResolver.ResolveAsync(User, cancellationToken);

    private static int StatusFor(ChatOperationStatus status) => status switch
    {
        ChatOperationStatus.NotFound => StatusCodes.Status404NotFound,
        ChatOperationStatus.Validation => StatusCodes.Status400BadRequest,
        ChatOperationStatus.Conflict => StatusCodes.Status409Conflict,
        ChatOperationStatus.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}

internal static class ChatAttachmentDownloadHardening
{
    public static string SanitizeContentType(string? contentType)
        => ChatAttachmentContentPolicy.NormalizeAllowedContentType(contentType)
            ?? ChatAttachmentContentPolicy.BinaryContentType;

    public static string SanitizeFileName(string? fileName)
    {
        var candidate = string.IsNullOrWhiteSpace(fileName) ? "download.bin" : Path.GetFileName(fileName.Trim());
        if (string.IsNullOrWhiteSpace(candidate) || candidate is "." or "..")
        {
            candidate = "download.bin";
        }

        Span<char> buffer = stackalloc char[Math.Min(candidate.Length, 180)];
        var written = 0;
        foreach (var ch in candidate)
        {
            if (written >= buffer.Length)
            {
                break;
            }

            if (char.IsControl(ch) || ch is '"' or '\\' or '/' or '\r' or '\n')
            {
                buffer[written++] = '_';
                continue;
            }

            buffer[written++] = ch;
        }

        var sanitized = written == 0 ? "download.bin" : new string(buffer[..written]);
        return sanitized;
    }

    public static string ContentDisposition(string fileName)
    {
        var ascii = new string(fileName.Select(ch => ch <= 0x7F && ch is not '"' and not '\\' ? ch : '_').ToArray());
        if (string.IsNullOrWhiteSpace(ascii))
        {
            ascii = "download.bin";
        }

        var encoded = Uri.EscapeDataString(fileName);
        return $"attachment; filename=\"{ascii}\"; filename*=UTF-8''{encoded}";
    }
}
