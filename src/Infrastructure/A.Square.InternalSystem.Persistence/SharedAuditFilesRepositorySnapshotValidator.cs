using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

internal static class SharedAuditFilesRepositorySnapshotValidator
{
    private static readonly HashSet<string> SafeFileKeys = new(StringComparer.Ordinal)
    {
        "id",
        "owner_employee_id",
        "current_version_id",
        "version_id",
        "version_number",
        "uploaded_by_employee_id",
        "size_bytes",
        "content_type",
        "scan_status",
        "is_archived",
        "archived_by_employee_id",
        "archived_at",
        "created_at",
        "updated_at",
        "has_description",
        "snapshot_schema_version",
        "repository_file_id",
    };

    private static readonly HashSet<string> SafeUpdatedKeys =
        new(SafeFileKeys, StringComparer.Ordinal) { "changed_fields" };

    private static readonly HashSet<string> SafeLinkKeys = new(StringComparer.Ordinal)
    {
        "id",
        "owner_employee_id",
        "is_archived",
        "archived_by_employee_id",
        "archived_at",
        "created_at",
        "updated_at",
        "has_description",
        "snapshot_schema_version",
    };

    private static readonly HashSet<string> SafeLinkUpdatedKeys =
        new(SafeLinkKeys, StringComparer.Ordinal) { "changed_fields" };

    private static readonly HashSet<string> ForbiddenKeys = new(StringComparer.Ordinal)
    {
        "display_name",
        "description",
        "original_file_name",
        "sha256_hash",
        "sha256",
        "blob_container",
        "blob_key",
        "url",
        "sas",
    };

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (string.Equals(request.ResourceType, FilesRepositoryAuditCodes.ResourceType, StringComparison.Ordinal))
        {
            ValidateFile(request);
            return;
        }

        if (string.Equals(request.ResourceType, FilesRepositoryAuditCodes.ResourceTypeLink, StringComparison.Ordinal))
        {
            ValidateLink(request);
            return;
        }

        throw new ArgumentException(
            "Files Repository audit events must use the RepositoryFile or RepositoryExternalLink resource type.");
    }

    private static void ValidateFile(SharedAuditEventAppendRequest request)
    {
        switch (request.ActionCode)
        {
            case FilesRepositoryAuditCodes.FileUploaded:
            case FilesRepositoryAuditCodes.FileReplaced:
                ValidateSuccess(request.AfterSnapshot, SafeFileKeys);
                break;
            case FilesRepositoryAuditCodes.FileMetadataUpdated:
                ValidateSuccess(request.BeforeSnapshot, SafeFileKeys);
                ValidateSuccess(request.AfterSnapshot, SafeUpdatedKeys);
                break;
            case FilesRepositoryAuditCodes.FileArchived:
            case FilesRepositoryAuditCodes.FileRestored:
                ValidateSuccess(request.BeforeSnapshot, SafeFileKeys);
                ValidateSuccess(request.AfterSnapshot, SafeFileKeys);
                break;
            case FilesRepositoryAuditCodes.FileManageDenied:
                ValidateDenied(request);
                break;
            default:
                throw new ArgumentException($"Unsupported Files Repository audit action '{request.ActionCode}'.");
        }
    }

    private static void ValidateLink(SharedAuditEventAppendRequest request)
    {
        switch (request.ActionCode)
        {
            case FilesRepositoryAuditCodes.ExternalLinkCreated:
                ValidateSuccess(request.AfterSnapshot, SafeLinkKeys);
                break;
            case FilesRepositoryAuditCodes.ExternalLinkUpdated:
                ValidateSuccess(request.BeforeSnapshot, SafeLinkKeys);
                ValidateSuccess(request.AfterSnapshot, SafeLinkUpdatedKeys);
                break;
            case FilesRepositoryAuditCodes.ExternalLinkArchived:
            case FilesRepositoryAuditCodes.ExternalLinkRestored:
                ValidateSuccess(request.BeforeSnapshot, SafeLinkKeys);
                ValidateSuccess(request.AfterSnapshot, SafeLinkKeys);
                break;
            case FilesRepositoryAuditCodes.ExternalLinkManageDenied:
                ValidateDenied(request);
                break;
            default:
                throw new ArgumentException($"Unsupported Files Repository audit action '{request.ActionCode}'.");
        }
    }

    private static void ValidateDenied(SharedAuditEventAppendRequest request)
    {
        if (request.BeforeSnapshot is not null || request.AfterSnapshot is not null || request.SnapshotSchemaVersion is not null)
        {
            throw new ArgumentException("Denied Files Repository audit events must not include snapshots.");
        }
    }

    private static void ValidateSuccess(JsonDocument? snapshot, HashSet<string> allowedKeys)
    {
        if (snapshot is null)
        {
            throw new ArgumentException("Successful Files Repository audit events require snapshots.");
        }

        foreach (var property in snapshot.RootElement.EnumerateObject())
        {
            if (ForbiddenKeys.Contains(property.Name))
            {
                throw new ArgumentException($"Forbidden snapshot field '{property.Name}'.");
            }

            if (!allowedKeys.Contains(property.Name))
            {
                throw new ArgumentException($"Unexpected snapshot field '{property.Name}'.");
            }
        }
    }
}
