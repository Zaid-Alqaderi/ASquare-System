using System.Text.Json;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Domain;

namespace A.Square.InternalSystem.FilesRepository.Application;

public static class FilesRepositoryAuditSnapshots
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static readonly string[] ChangedFieldCodes = ["display_name", "description"];

    public static JsonDocument BuildSafeFileSnapshot(
        RepositoryFile file,
        RepositoryFileVersion currentVersion,
        StoredFileObject storedObject,
        IReadOnlyList<string>? changedFields = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["id"] = file.Id,
            ["owner_employee_id"] = file.OwnerEmployeeId,
            ["current_version_id"] = file.CurrentVersionId,
            ["version_number"] = currentVersion.VersionNumber,
            ["uploaded_by_employee_id"] = currentVersion.UploadedByEmployeeId,
            ["size_bytes"] = storedObject.SizeBytes,
            ["content_type"] = storedObject.ContentType,
            ["scan_status"] = storedObject.ScanStatus,
            ["is_archived"] = file.IsArchived,
            ["archived_by_employee_id"] = file.ArchivedByEmployeeId,
            ["archived_at"] = FormatInstant(file.ArchivedAt),
            ["created_at"] = FormatInstant(file.CreatedAt),
            ["updated_at"] = FormatInstant(file.UpdatedAt),
            ["has_description"] = file.Description is not null,
            ["snapshot_schema_version"] = FilesRepositoryAuditCodes.SnapshotSchemaVersion,
        };

        if (changedFields is not null)
        {
            payload["changed_fields"] = changedFields
                .Distinct(StringComparer.Ordinal)
                .OrderBy(field => field, StringComparer.Ordinal)
                .ToArray();
        }

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    public static JsonDocument BuildSafeVersionSnapshot(
        RepositoryFile file,
        RepositoryFileVersion version,
        StoredFileObject storedObject)
    {
        var payload = new Dictionary<string, object?>
        {
            ["repository_file_id"] = file.Id,
            ["version_id"] = version.Id,
            ["version_number"] = version.VersionNumber,
            ["owner_employee_id"] = file.OwnerEmployeeId,
            ["uploaded_by_employee_id"] = version.UploadedByEmployeeId,
            ["size_bytes"] = storedObject.SizeBytes,
            ["content_type"] = storedObject.ContentType,
            ["scan_status"] = storedObject.ScanStatus,
            ["snapshot_schema_version"] = FilesRepositoryAuditCodes.SnapshotSchemaVersion,
        };

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    public static JsonDocument BuildSafeExternalLinkSnapshot(
        RepositoryExternalLink link,
        IReadOnlyList<string>? changedFields = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["id"] = link.Id,
            ["owner_employee_id"] = link.OwnerEmployeeId,
            ["is_archived"] = link.IsArchived,
            ["archived_by_employee_id"] = link.ArchivedByEmployeeId,
            ["archived_at"] = FormatInstant(link.ArchivedAt),
            ["created_at"] = FormatInstant(link.CreatedAt),
            ["updated_at"] = FormatInstant(link.UpdatedAt),
            ["has_description"] = link.Description is not null,
            ["snapshot_schema_version"] = FilesRepositoryAuditCodes.SnapshotSchemaVersion,
        };

        if (changedFields is not null)
        {
            payload["changed_fields"] = changedFields
                .Distinct(StringComparer.Ordinal)
                .OrderBy(field => field, StringComparer.Ordinal)
                .ToArray();
        }

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    private static string? FormatInstant(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK");
}
