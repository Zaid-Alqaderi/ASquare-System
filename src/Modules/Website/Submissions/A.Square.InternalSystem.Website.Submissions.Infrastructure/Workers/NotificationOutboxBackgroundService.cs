using System.Text.Json;
using A.Square.InternalSystem.Email;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Workers;

internal sealed class NotificationOutboxBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<SubmissionsWorkerOptions> workerOptions,
    TimeProvider timeProvider,
    ILogger<NotificationOutboxBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!workerOptions.Value.Enabled)
        {
            logger.LogInformation("Notification outbox worker is disabled by configuration.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Notification outbox worker iteration failed.");
            }

            var delay = TimeSpan.FromSeconds(Math.Max(1, workerOptions.Value.PollIntervalSeconds));
            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    internal async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IInternalSystemDbSession>();
        var email = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var options = workerOptions.Value;
        var now = timeProvider.GetUtcNow();

        var recovered = await RecoverStaleClaimsAsync(db, now, options, cancellationToken);
        if (recovered > 0)
        {
            logger.LogWarning(
                "Reset {Count} notification outbox row(s) stuck in Processing for over {Minutes} minute(s) back to Pending.",
                recovered,
                Math.Max(1, options.ProcessingTimeoutMinutes));
        }

        var rows = await ClaimBatchAsync(db, now, options, cancellationToken);

        foreach (var row in rows)
        {
            try
            {
                var (subject, body) = BuildMessage(row);
                await email.SendAsync(
                    new EmailMessage
                    {
                        ToEmail = row.Recipient,
                        Subject = subject,
                        TextBody = body,
                    },
                    cancellationToken);

                row.Status = NotificationOutboxStatuses.Sent;
                row.SentAt = timeProvider.GetUtcNow();
                row.ClaimedAt = null;
                row.LastError = null;
            }
            catch (Exception ex)
            {
                row.AttemptCount += 1;
                row.ClaimedAt = null;
                row.LastError = Truncate(ex.Message, 2000);
                if (row.AttemptCount >= Math.Max(1, options.MaxAttempts))
                {
                    row.Status = NotificationOutboxStatuses.DeadLetter;
                }
                else
                {
                    row.Status = NotificationOutboxStatuses.Failed;
                    var backoffMinutes = Math.Min(60, Math.Pow(2, Math.Min(row.AttemptCount, 6)));
                    row.NextAttemptAt = timeProvider.GetUtcNow().AddMinutes(backoffMinutes);
                }

                logger.LogWarning(
                    ex,
                    "Failed to send notification outbox {OutboxId} attempt {Attempt}.",
                    row.Id,
                    row.AttemptCount);
            }

            // Persist each outcome immediately so a crash mid-batch can only re-send the row being processed,
            // not every row already sent earlier in the batch.
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Resets rows abandoned in Processing (worker crash / shutdown between claim and completion) back to Pending.
    /// A row with no claim timestamp predates claim tracking and is treated as abandoned.
    /// </summary>
    private static async Task<int> RecoverStaleClaimsAsync(
        IInternalSystemDbSession db,
        DateTimeOffset now,
        SubmissionsWorkerOptions options,
        CancellationToken cancellationToken)
    {
        var staleBefore = now.AddMinutes(-Math.Max(1, options.ProcessingTimeoutMinutes));
        return await db.Set<NotificationOutbox>()
            .Where(row => row.Status == NotificationOutboxStatuses.Processing
                && (row.ClaimedAt == null || row.ClaimedAt < staleBefore))
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(row => row.Status, NotificationOutboxStatuses.Pending)
                    .SetProperty(row => row.ClaimedAt, (DateTimeOffset?)null),
                cancellationToken);
    }

    /// <summary>
    /// Claims a batch atomically: rows are locked with FOR UPDATE SKIP LOCKED inside a transaction, marked
    /// Processing with a claim timestamp, and committed, so concurrent workers never receive the same row.
    /// </summary>
    private static async Task<List<NotificationOutbox>> ClaimBatchAsync(
        IInternalSystemDbSession db,
        DateTimeOffset now,
        SubmissionsWorkerOptions options,
        CancellationToken cancellationToken)
    {
        var batchSize = Math.Max(1, options.BatchSize);
        var pending = NotificationOutboxStatuses.Pending;
        var failed = NotificationOutboxStatuses.Failed;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var rows = await db.Set<NotificationOutbox>()
            .FromSql($"""
                SELECT * FROM internal.notification_outbox
                WHERE status IN ({pending}, {failed}) AND next_attempt_at <= {now}
                ORDER BY next_attempt_at
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        foreach (var row in rows)
        {
            row.Status = NotificationOutboxStatuses.Processing;
            row.ClaimedAt = now;
        }

        if (rows.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return rows;
    }

    private static (string Subject, string Body) BuildMessage(NotificationOutbox row)
    {
        var referenceCode = TryReadReferenceCode(row.PayloadJson) ?? row.AggregateId.ToString("D");
        return row.NotificationType switch
        {
            NotificationTypes.ServiceRequestReceipt => (
                $"We received your service request ({referenceCode})",
                $"Thank you. Your service request reference code is {referenceCode}."),
            NotificationTypes.MeetingBookingReceipt => (
                $"We received your meeting request ({referenceCode})",
                $"Thank you. Your meeting booking reference code is {referenceCode}."),
            NotificationTypes.CareerApplicationReceipt => (
                $"We received your application ({referenceCode})",
                $"Thank you. Your career application reference code is {referenceCode}."),
            "ChatDirectMessage" => BuildChatDirectMessageEmail(row),
            "ChatMemberAdded" => BuildChatMemberAddedEmail(row),
            "ChatMemberRemoved" => BuildChatMemberRemovedEmail(row),
            _ => (
                "A Square notification",
                $"Reference: {referenceCode}"),
        };
    }

    private static (string, string) BuildChatDirectMessageEmail(NotificationOutbox row)
    {
        var senderName = TryReadStringProperty(row.PayloadJson, "senderName") ?? "A colleague";
        var preview = TryReadStringProperty(row.PayloadJson, "preview");
        var body = string.IsNullOrWhiteSpace(preview)
            ? $"You have a new direct message from {senderName} on A.Square Chat."
            : $"You have a new direct message from {senderName}: \"{preview}\"";
        return ($"New message from {senderName}", body);
    }

    private static (string, string) BuildChatMemberAddedEmail(NotificationOutbox row)
    {
        var title = TryReadStringProperty(row.PayloadJson, "conversationTitle");
        var actor = TryReadStringProperty(row.PayloadJson, "actorName") ?? "A colleague";
        var label = string.IsNullOrWhiteSpace(title) ? "a group conversation" : $"\"{title}\"";
        return (
            $"You were added to {label}",
            $"{actor} added you to {label} on A.Square Chat.");
    }

    private static (string, string) BuildChatMemberRemovedEmail(NotificationOutbox row)
    {
        var title = TryReadStringProperty(row.PayloadJson, "conversationTitle");
        var label = string.IsNullOrWhiteSpace(title) ? "a group conversation" : $"\"{title}\"";
        return (
            $"You were removed from {label}",
            $"You have been removed from {label} on A.Square Chat.");
    }

    private static string? TryReadStringProperty(string payloadJson, string key)
    {
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            if (document.RootElement.TryGetProperty(key, out var value)
                && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static string? TryReadReferenceCode(string payloadJson)
    {
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            if (document.RootElement.TryGetProperty("referenceCode", out var value)
                && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
