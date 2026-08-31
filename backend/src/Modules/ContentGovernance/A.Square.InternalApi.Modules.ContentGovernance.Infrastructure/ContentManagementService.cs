using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using A.Square.InternalApi.Modules.ContentGovernance.Application;
using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.ContentGovernance.Infrastructure;

internal sealed partial class ContentManagementService(
    PublicWebsiteDbContext dbContext,
    IContentMutationReadiness mutationReadiness,
    TimeProvider timeProvider) : IContentManagementService
{
    private const string ValidationError = "ASQ-CONTENT-VALIDATION";
    private const string NotFoundError = "ASQ-CONTENT-NOT-FOUND";
    private const string ConflictError = "ASQ-CONTENT-CONFLICT";
    private const string DependencyUnavailableError = "ASQ-CONTENT-DEPENDENCY-UNAVAILABLE";

    private static ContentOperationResult<T> Validation<T>() =>
        ContentOperationResult<T>.Failure(ContentOperationError.Validation, ValidationError);

    private static ContentOperationResult<T> NotFound<T>() =>
        ContentOperationResult<T>.Failure(ContentOperationError.NotFound, NotFoundError);

    private static ContentOperationResult<T> Conflict<T>() =>
        ContentOperationResult<T>.Failure(ContentOperationError.Conflict, ConflictError);

    private static ContentOperationResult<T> DependencyUnavailable<T>() =>
        ContentOperationResult<T>.Failure(
            ContentOperationError.DependencyUnavailable,
            DependencyUnavailableError);

    private async ValueTask<bool> MutationIsReadyAsync(CancellationToken cancellationToken) =>
        await mutationReadiness.IsReadyAsync(cancellationToken);

    private DateTimeOffset UtcNow() => timeProvider.GetUtcNow();

    private static string Checksum<T>(T content) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(content)))
            .ToLowerInvariant();

    private static bool IsValidActor(ContentActorContext actor) =>
        actor.TenantId != Guid.Empty
        && actor.ObjectId != Guid.Empty
        && actor.CorrelationId != Guid.Empty;

    private static bool TryNormalize(
        string? value,
        int maximumLength,
        bool required,
        out string? normalized)
    {
        normalized = value?.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Trim();
        if (required && string.IsNullOrWhiteSpace(normalized)
            || normalized?.Length > maximumLength
            || normalized?.Any(character =>
                char.IsControl(character) && character is not '\n' and not '\t') is true)
        {
            normalized = null;
            return false;
        }

        return true;
    }

    private void AddAudit(
        string action,
        string subjectKind,
        Guid subjectId,
        Guid? revisionId,
        ContentActorContext actor)
    {
        dbContext.Set<ContentAuthorizationAuditEvent>().Add(new ContentAuthorizationAuditEvent
        {
            Id = Guid.NewGuid(),
            OccurredAt = UtcNow(),
            ActorTenantId = actor.TenantId,
            ActorObjectId = actor.ObjectId,
            Action = action,
            SubjectKind = subjectKind,
            SubjectId = subjectId,
            RevisionId = revisionId,
            Result = "Succeeded",
            CorrelationId = actor.CorrelationId,
        });
    }

    private static bool IsConcurrencyOrImmutableHistory(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbException { SqlState: "ASQ01" })
            {
                return true;
            }
        }

        return false;
    }

    private async Task<ContentOperationResult<T>> SaveAsync<T>(
        Func<Task<T>> readResult,
        CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return ContentOperationResult<T>.Success(await readResult());
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict<T>();
        }
        catch (DbUpdateException exception) when (IsConcurrencyOrImmutableHistory(exception))
        {
            return Conflict<T>();
        }
    }
}
