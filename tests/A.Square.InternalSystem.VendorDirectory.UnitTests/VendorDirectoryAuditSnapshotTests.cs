using System.Reflection;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Domain;

namespace A.Square.InternalSystem.VendorDirectory.UnitTests;

public sealed class VendorDirectoryAuditSnapshotTests
{
    private static readonly string[] ForbiddenKeys =
    [
        "display_name",
        "full_name",
        "job_title",
        "email",
        "phone_number",
        "phone",
        "url",
        "description",
        "address",
        "internal_notes",
        "service_name",
        "contacts",
        "service_offerings",
        "links",
    ];

    [Fact]
    public void BuildSafeVendorSnapshot_contains_only_safe_metadata_counts_and_flags()
    {
        var vendor = NewVendor();
        vendor.Contacts.Add(new VendorContact(
            Guid.NewGuid(), vendor.Id, "Secret Contact", "Secret Title",
            "secret@example.com", "555-0100", true, vendor.CreatedAt));
        vendor.ServiceOfferings.Add(new VendorServiceOffering(
            Guid.NewGuid(), vendor.Id, "Secret Service", "Secret Offering", vendor.CreatedAt));
        vendor.Links.Add(new VendorLink(
            Guid.NewGuid(), vendor.Id, "Website", "https://secret.example.com/", vendor.CreatedAt));

        using var snapshot = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(vendor);
        var root = snapshot.RootElement;

        Assert.Equal(vendor.Id, root.GetProperty("id").GetGuid());
        Assert.Equal("Venue", root.GetProperty("category").GetString());
        Assert.Equal(VendorStatuses.Active, root.GetProperty("status").GetString());
        Assert.False(root.GetProperty("is_archived").GetBoolean());
        Assert.Equal(1, root.GetProperty("contact_count").GetInt32());
        Assert.Equal(1, root.GetProperty("service_offering_count").GetInt32());
        Assert.Equal(1, root.GetProperty("link_count").GetInt32());
        Assert.True(root.GetProperty("has_description").GetBoolean());
        Assert.True(root.GetProperty("has_address").GetBoolean());
        Assert.True(root.GetProperty("has_internal_notes").GetBoolean());
        AssertNoForbiddenKeys(root);
        Assert.DoesNotContain("Secret Vendor", snapshot.RootElement.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("Secret Contact", snapshot.RootElement.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("secret@example.com", snapshot.RootElement.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("https://secret.example.com", snapshot.RootElement.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("Secret Service", snapshot.RootElement.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public void Changed_fields_are_sorted_and_deduplicated()
    {
        using var snapshot = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(
            NewVendor(),
            ["status", "display_name", "contacts", "status", "address"]);

        var changed = snapshot.RootElement.GetProperty("changed_fields")
            .EnumerateArray()
            .Select(item => item.GetString())
            .ToArray();

        Assert.Equal(["address", "contacts", "display_name", "status"], changed);
    }

    [Fact]
    public void Denial_audit_contract_requires_null_snapshots_and_schema_version()
    {
        var valid = DeniedRequest(before: null, after: null, schemaVersion: null);
        InvokeSnapshotValidator(valid);

        using var unsafeSnapshot = JsonDocument.Parse("""{"display_name":"Secret"}""");
        var invalidBefore = DeniedRequest(unsafeSnapshot, null, null);
        var invalidAfter = DeniedRequest(null, unsafeSnapshot, null);
        var invalidSchema = DeniedRequest(null, null, 1);

        AssertValidatorRejects(invalidBefore);
        AssertValidatorRejects(invalidAfter);
        AssertValidatorRejects(invalidSchema);
    }

    private static SharedAuditEventAppendRequest DeniedRequest(
        JsonDocument? before,
        JsonDocument? after,
        int? schemaVersion) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            VendorDirectoryAuditCodes.ModuleCode,
            VendorDirectoryAuditCodes.VendorManageDenied,
            VendorDirectoryAuditCodes.ResourceType,
            Guid.NewGuid(),
            SharedAuditOutcomes.Denied,
            before,
            after,
            schemaVersion,
            DateTimeOffset.UtcNow);

    private static void AssertValidatorRejects(SharedAuditEventAppendRequest request)
    {
        var exception = Assert.Throws<TargetInvocationException>(() => InvokeSnapshotValidator(request));
        Assert.IsType<ArgumentException>(exception.InnerException);
    }

    private static void InvokeSnapshotValidator(SharedAuditEventAppendRequest request)
    {
        var validator = typeof(DatabaseVendorDirectoryCommandService).Assembly.GetType(
            "A.Square.InternalSystem.Persistence.SharedAuditVendorDirectorySnapshotValidator");
        Assert.NotNull(validator);
        var validate = validator.GetMethod("Validate", BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(validate);
        validate.Invoke(null, [request]);
    }

    private static void AssertNoForbiddenKeys(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                Assert.DoesNotContain(property.Name, ForbiddenKeys);
                AssertNoForbiddenKeys(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                AssertNoForbiddenKeys(item);
            }
        }
    }

    private static Vendor NewVendor() =>
        new(
            Guid.NewGuid(),
            "Secret Vendor",
            "Venue",
            "Secret Description",
            "Secret Address",
            "Secret Notes",
            VendorStatuses.Active,
            Guid.NewGuid(),
            new DateTimeOffset(2026, 9, 18, 12, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(),
            WellKnownDepartmentIds.Events);
}
