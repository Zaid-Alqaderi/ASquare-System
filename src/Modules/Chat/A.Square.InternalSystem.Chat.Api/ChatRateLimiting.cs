using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Chat.Api;

public static class ChatRateLimitingPolicyNames
{
    public const string Operation = "chat-operation";
    public const string Message = "chat-message";
    public const string Attachment = "chat-attachment";
}

public sealed class ChatRateLimitingOptions
{
    public const string SectionName = "Chat:RateLimiting";

    public int MessagePermitLimit { get; set; } = 30;

    public int MessageWindowSeconds { get; set; } = 60;

    public int AttachmentPermitLimit { get; set; } = 5;

    public int AttachmentWindowSeconds { get; set; } = 60;

    /// <summary>
    /// Concurrent in-flight Chat requests per user (everything except send and upload, which have their
    /// own windows). A screen load issues several reads at once, so this is well above one.
    /// </summary>
    public int OperationPermitLimit { get; set; } = 8;

    /// <summary>Requests beyond the permit limit wait in this queue instead of failing with 429.</summary>
    public int QueueLimit { get; set; } = 16;

    public long MaxMessagePayloadBytes { get; set; } = 256 * 1024;

    public long MaxAttachmentPayloadBytes { get; set; } = 25 * 1024 * 1024;

    public int CommandDeadlineSeconds { get; set; } = 15;

    public int UploadDeadlineSeconds { get; set; } = 60;
}

public static class ChatRateLimitingServiceCollectionExtensions
{
    public static IServiceCollection AddChatRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<ChatRateLimitingOptions>()
            .Bind(configuration.GetSection(ChatRateLimitingOptions.SectionName));
        var settings = configuration
            .GetSection(ChatRateLimitingOptions.SectionName)
            .Get<ChatRateLimitingOptions>() ?? new ChatRateLimitingOptions();
        var messageLimit = Math.Max(1, settings.MessagePermitLimit);
        var messageWindow = TimeSpan.FromSeconds(Math.Max(1, settings.MessageWindowSeconds));
        var attachmentLimit = Math.Max(1, settings.AttachmentPermitLimit);
        var attachmentWindow = TimeSpan.FromSeconds(Math.Max(1, settings.AttachmentWindowSeconds));
        var operationLimit = Math.Max(1, settings.OperationPermitLimit);
        var queueLimit = Math.Max(0, settings.QueueLimit);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = static async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "application/problem+json";
                // Fixed-window limiters (send, upload) know when the window resets; the concurrency limiter has no
                // such metadata, and a slot frees as soon as any in-flight request ends, so 1 s is right there.
                var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                    : 1;
                context.HttpContext.Response.Headers.RetryAfter =
                    retryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
                await context.HttpContext.Response.WriteAsJsonAsync(
                    new
                    {
                        type = "https://httpstatuses.com/429",
                        title = "Too many chat requests.",
                        status = StatusCodes.Status429TooManyRequests,
                        detail = "The chat operation is temporarily rate limited.",
                        errorCode = "ASQ-CHAT-RATE-LIMITED",
                        traceId = context.HttpContext.TraceIdentifier,
                    },
                    cancellationToken);
            };

            options.AddPolicy(
                ChatRateLimitingPolicyNames.Operation,
                httpContext => RateLimitPartition.GetConcurrencyLimiter(
                    ActorKey(httpContext),
                    _ => new ConcurrencyLimiterOptions
                    {
                        PermitLimit = operationLimit,
                        QueueLimit = queueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    }));
            options.AddPolicy(
                ChatRateLimitingPolicyNames.Message,
                httpContext => RateLimitPartition.GetFixedWindowLimiter(
                    ConversationKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = messageLimit,
                        Window = messageWindow,
                        QueueLimit = 0,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        AutoReplenishment = true,
                    }));
            options.AddPolicy(
                ChatRateLimitingPolicyNames.Attachment,
                httpContext => RateLimitPartition.GetFixedWindowLimiter(
                    ConversationKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = attachmentLimit,
                        Window = attachmentWindow,
                        QueueLimit = 0,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        AutoReplenishment = true,
                    }));
        });

        return services;
    }

    public static IApplicationBuilder UseChatOperationalLimits(this IApplicationBuilder app) =>
        app.UseMiddleware<ChatOperationalLimitsMiddleware>();

    private static string ConversationKey(HttpContext context) =>
        $"{ActorKey(context)}:{(context.Request.RouteValues.TryGetValue("conversationId", out var conversationId) ? conversationId : "unknown")}";

    private static string ActorKey(HttpContext context) =>
        ChatRequestIdentity.ResolveRateLimitActorKey(context);
}

internal sealed class ChatOperationalLimitsMiddleware(
    RequestDelegate next,
    IOptions<ChatRateLimitingOptions> options,
    ILogger<ChatOperationalLimitsMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var kind = Classify(context);
        if (kind is null)
        {
            await next(context);
            return;
        }

        var settings = options.Value;
        var maxBytes = kind == RequestKind.Attachment
            ? Math.Max(1, settings.MaxAttachmentPayloadBytes)
            : Math.Max(1, settings.MaxMessagePayloadBytes);
        var deadline = TimeSpan.FromSeconds(Math.Max(
            1,
            kind == RequestKind.Attachment
                ? settings.UploadDeadlineSeconds
                : settings.CommandDeadlineSeconds));
        var maxBodySize = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (maxBodySize is not null && !maxBodySize.IsReadOnly)
        {
            maxBodySize.MaxRequestBodySize = maxBytes;
        }

        // Reject oversized bodies before they are fully buffered (TestServer and proxies may not
        // enforce IHttpMaxRequestBodySizeFeature the same way Kestrel does).
        if (context.Request.ContentLength is long contentLength && contentLength > maxBytes)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(
                new
                {
                    type = "https://httpstatuses.com/413",
                    title = "Chat request payload is too large.",
                    status = StatusCodes.Status413PayloadTooLarge,
                    detail = "The chat request body exceeds the configured size limit.",
                    errorCode = "ASQ-CHAT-PAYLOAD-TOO-LARGE",
                    traceId = context.TraceIdentifier,
                },
                CancellationToken.None);
            return;
        }

        var originalAborted = context.RequestAborted;
        using var deadlineCts = CancellationTokenSource.CreateLinkedTokenSource(originalAborted);
        deadlineCts.CancelAfter(deadline);
        context.RequestAborted = deadlineCts.Token;
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (
            deadlineCts.IsCancellationRequested
            && !originalAborted.IsCancellationRequested
            && !context.Response.HasStarted)
        {
            logger.LogWarning("Chat request exceeded its configured deadline.");
            context.Response.StatusCode = StatusCodes.Status408RequestTimeout;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(
                new
                {
                    type = "https://httpstatuses.com/408",
                    title = "Chat request timed out.",
                    status = StatusCodes.Status408RequestTimeout,
                    detail = "The chat operation exceeded its configured deadline.",
                    errorCode = "ASQ-CHAT-DEADLINE-EXCEEDED",
                    traceId = context.TraceIdentifier,
                },
                CancellationToken.None);
        }
        finally
        {
            context.RequestAborted = originalAborted;
        }
    }

    private static RequestKind? Classify(HttpContext context)
    {
        if (!HttpMethods.IsPost(context.Request.Method)
            && !HttpMethods.IsPut(context.Request.Method)
            && !HttpMethods.IsDelete(context.Request.Method))
        {
            return null;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        if (!path.StartsWith("/api/internal/v1/chat/", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Both are binary payloads, not small JSON commands: MaxMessagePayloadBytes (256 KB by default) is
        // far smaller than a real attachment or photo, so either route being misclassified as a Command
        // would 413 a legitimate upload before it ever reaches the controller's own validation.
        var isBinaryUpload = path.EndsWith("/attachments", StringComparison.OrdinalIgnoreCase)
            || (HttpMethods.IsPut(context.Request.Method) && path.EndsWith("/picture", StringComparison.OrdinalIgnoreCase));
        return isBinaryUpload ? RequestKind.Attachment : RequestKind.Command;
    }

    private enum RequestKind
    {
        Command,
        Attachment,
    }
}
