using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.FilesRepository.UnitTests;

public sealed class FilesRepositoryAuditSnapshotPrivacyTests
{
    [Fact]
    public void Shared_audit_snapshots_exclude_sensitive_fields()
    {
        var now = DateTimeOffset.UtcNow;
        var file = new RepositoryFile(
            Guid.NewGuid(),
            "Secret Name",
            "Secret Description",
            Guid.NewGuid(),
            Guid.NewGuid(),
            now,
            Guid.NewGuid());
        var version = new RepositoryFileVersion(
            file.CurrentVersionId,
            file.Id,
            1,
            Guid.NewGuid(),
            "secret.pdf",
            Guid.NewGuid(),
            now);
        var stored = new StoredFileObject(
            version.StoredFileObjectId,
            "internal-files",
            "repository/key",
            "application/pdf",
            10,
            new string('a', 64),
            FileScanStatuses.Clean,
            now,
            now);

        using var snapshot = FilesRepositoryAuditSnapshots.BuildSafeFileSnapshot(file, version, stored);
        AssertRecursivePrivacy(snapshot.RootElement);

        var request = new SharedAuditEventAppendRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            FilesRepositoryAuditCodes.ModuleCode,
            FilesRepositoryAuditCodes.FileUploaded,
            FilesRepositoryAuditCodes.ResourceType,
            file.Id,
            SharedAuditOutcomes.Succeeded,
            null,
            snapshot,
            FilesRepositoryAuditCodes.SnapshotSchemaVersion,
            now);
        SharedAuditFilesRepositorySnapshotValidator.Validate(request);
    }

    [Fact]
    public void Denied_audit_rejects_any_snapshot_payload()
    {
        using var snapshot = FilesRepositoryAuditSnapshots.BuildSafeFileSnapshot(
            new RepositoryFile(Guid.NewGuid(), "n", null, Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid()),
            new RepositoryFileVersion(Guid.NewGuid(), Guid.NewGuid(), 1, Guid.NewGuid(), "a.pdf", Guid.NewGuid(), DateTimeOffset.UtcNow),
            new StoredFileObject(
                Guid.NewGuid(),
                "internal-files",
                "k",
                "application/pdf",
                1,
                new string('b', 64),
                FileScanStatuses.Clean,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow));

        var denied = new SharedAuditEventAppendRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            FilesRepositoryAuditCodes.ModuleCode,
            FilesRepositoryAuditCodes.FileManageDenied,
            FilesRepositoryAuditCodes.ResourceType,
            Guid.NewGuid(),
            SharedAuditOutcomes.Denied,
            null,
            null,
            null,
            DateTimeOffset.UtcNow);
        SharedAuditFilesRepositorySnapshotValidator.Validate(denied);

        var withSnapshot = denied with { AfterSnapshot = snapshot, SnapshotSchemaVersion = 1 };
        Assert.Throws<ArgumentException>(() => SharedAuditFilesRepositorySnapshotValidator.Validate(withSnapshot));
    }

    [Fact]
    public void Version_snapshot_also_excludes_names_and_storage_keys()
    {
        var file = new RepositoryFile(Guid.NewGuid(), "Hidden", "Desc", Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid());
        var version = new RepositoryFileVersion(Guid.NewGuid(), file.Id, 2, Guid.NewGuid(), "hidden.docx", Guid.NewGuid(), DateTimeOffset.UtcNow);
        var stored = new StoredFileObject(
            version.StoredFileObjectId,
            "internal-files",
            "repository/secret-key",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            20,
            new string('c', 64),
            FileScanStatuses.Clean,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        using var snapshot = FilesRepositoryAuditSnapshots.BuildSafeVersionSnapshot(file, version, stored);
        var json = snapshot.RootElement.GetRawText();
        Assert.DoesNotContain("Hidden", json, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden.docx", json, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-key", json, StringComparison.Ordinal);
        Assert.True(snapshot.RootElement.TryGetProperty("version_id", out _));
        Assert.True(snapshot.RootElement.TryGetProperty("repository_file_id", out _));
        AssertRecursivePrivacy(snapshot.RootElement);
    }

    private static void AssertRecursivePrivacy(System.Text.Json.JsonElement element)
    {
        switch (element.ValueKind)
        {
            case System.Text.Json.JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    Assert.DoesNotContain("display_name", property.Name, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("original_file", property.Name, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("sha256", property.Name, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("blob_", property.Name, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("file_name", property.Name, StringComparison.OrdinalIgnoreCase);
                    Assert.False(
                        property.Name.Equals("description", StringComparison.OrdinalIgnoreCase) ||
                        property.Name.Equals("displayName", StringComparison.OrdinalIgnoreCase) ||
                        property.Name.Equals("path", StringComparison.OrdinalIgnoreCase) ||
                        property.Name.Equals("url", StringComparison.OrdinalIgnoreCase) ||
                        property.Name.Equals("sas", StringComparison.OrdinalIgnoreCase));
                    AssertRecursivePrivacy(property.Value);
                }

                break;
            case System.Text.Json.JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    AssertRecursivePrivacy(item);
                }

                break;
            case System.Text.Json.JsonValueKind.String:
                var text = element.GetString() ?? string.Empty;
                Assert.DoesNotContain("Secret Name", text, StringComparison.Ordinal);
                Assert.DoesNotContain("Secret Description", text, StringComparison.Ordinal);
                Assert.DoesNotContain("secret.pdf", text, StringComparison.Ordinal);
                Assert.DoesNotContain("hidden.docx", text, StringComparison.Ordinal);
                Assert.DoesNotContain("repository/key", text, StringComparison.Ordinal);
                Assert.DoesNotContain("secret-key", text, StringComparison.Ordinal);
                Assert.DoesNotContain(new string('a', 64), text, StringComparison.Ordinal);
                Assert.DoesNotContain(new string('c', 64), text, StringComparison.Ordinal);
                break;
        }
    }
}
