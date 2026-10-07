using System.Reflection;
using System.Runtime.CompilerServices;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Domain;

namespace A.Square.InternalSystem.VendorDirectory.UnitTests;

public sealed class VendorDirectoryAggregateValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Aggregate_allows_at_most_one_primary_contact()
    {
        var contacts = new[]
        {
            Contact(null, "Primary One", isPrimary: true),
            Contact(null, "Primary Two", isPrimary: true),
        };

        Assert.False(TryValidate(contacts: contacts, out var error));
        Assert.Contains("at most one primary", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("contacts")]
    [InlineData("offerings")]
    [InlineData("links")]
    public void Aggregate_enforces_each_collection_limit_of_100(string collection)
    {
        var contacts = collection == "contacts"
            ? Enumerable.Range(0, 101).Select(i => Contact(null, $"Contact {i}")).ToArray()
            : [];
        var offerings = collection == "offerings"
            ? Enumerable.Range(0, 101).Select(i => Offering(null, $"Service {i}")).ToArray()
            : [];
        var links = collection == "links"
            ? Enumerable.Range(0, 101).Select(i => Link(null, $"Type {i}")).ToArray()
            : [];

        Assert.False(TryValidate(contacts, offerings, links, out var error));
        Assert.Contains("limits", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("contacts")]
    [InlineData("offerings")]
    [InlineData("links")]
    public void Create_rejects_child_ids(string collection)
    {
        var id = Guid.NewGuid();
        var contacts = collection == "contacts" ? [Contact(id, "Ada")] : Array.Empty<VendorContactInput>();
        var offerings = collection == "offerings" ? [Offering(id, "Catering")] : Array.Empty<VendorServiceOfferingInput>();
        var links = collection == "links" ? [Link(id, "Website")] : Array.Empty<VendorLinkInput>();

        Assert.False(TryValidate(contacts, offerings, links, out var error, allowChildIds: false));
        Assert.Contains("must not specify an id", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("contacts")]
    [InlineData("offerings")]
    [InlineData("links")]
    public void Update_rejects_duplicate_child_ids(string collection)
    {
        var id = Guid.NewGuid();
        var contacts = collection == "contacts"
            ? [Contact(id, "Ada"), Contact(id, "Grace")]
            : Array.Empty<VendorContactInput>();
        var offerings = collection == "offerings"
            ? [Offering(id, "Catering"), Offering(id, "Lighting")]
            : Array.Empty<VendorServiceOfferingInput>();
        var links = collection == "links"
            ? [Link(id, "Website"), Link(id, "Social")]
            : Array.Empty<VendorLinkInput>();

        Assert.False(TryValidate(contacts, offerings, links, out var error, allowChildIds: true));
        Assert.Contains("more than once", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Update_reconciliation_rejects_foreign_child_ids()
    {
        var vendor = NewVendor();

        AssertReconciliationRejects(
            "TryReconcileContacts", vendor, new[] { Contact(Guid.NewGuid(), "Foreign") });
        AssertReconciliationRejects(
            "TryReconcileOfferings", vendor, new[] { Offering(Guid.NewGuid(), "Foreign") });
        AssertReconciliationRejects(
            "TryReconcileLinks", vendor, new[] { Link(Guid.NewGuid(), "Foreign") });
    }

    [Fact]
    public void Update_reconciliation_rejects_removed_child_ids()
    {
        var vendor = NewVendor();
        var contact = new VendorContact(Guid.NewGuid(), vendor.Id, "Removed", null, null, null, false, Now);
        var offering = new VendorServiceOffering(Guid.NewGuid(), vendor.Id, "Removed", null, Now);
        var link = new VendorLink(Guid.NewGuid(), vendor.Id, "Website", "https://example.com/", Now);
        contact.SoftRemove(Now.AddMinutes(1));
        offering.SoftRemove(Now.AddMinutes(1));
        link.SoftRemove(Now.AddMinutes(1));
        vendor.Contacts.Add(contact);
        vendor.ServiceOfferings.Add(offering);
        vendor.Links.Add(link);

        AssertReconciliationRejects(
            "TryReconcileContacts", vendor, new[] { Contact(contact.Id, contact.FullName) });
        AssertReconciliationRejects(
            "TryReconcileOfferings", vendor, new[] { Offering(offering.Id, offering.ServiceName) });
        AssertReconciliationRejects(
            "TryReconcileLinks", vendor, new[] { Link(link.Id, link.LinkType) });
    }

    private static void AssertReconciliationRejects(
        string methodName,
        Vendor vendor,
        object requested)
    {
        var method = typeof(DatabaseVendorDirectoryCommandService).GetMethod(
            methodName,
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.NotNull(method);

        // Rejection paths never touch DbSet inserts; uninitialized instance is enough to invoke them.
        var service = (DatabaseVendorDirectoryCommandService)RuntimeHelpers.GetUninitializedObject(
            typeof(DatabaseVendorDirectoryCommandService));
        object?[] arguments = [vendor, requested, Now.AddMinutes(2), null];

        var success = Assert.IsType<bool>(method.Invoke(service, arguments));

        Assert.False(success);
        Assert.Contains("does not belong", Assert.IsType<string>(arguments[3]), StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryValidate(
        IReadOnlyList<VendorContactInput> contacts,
        out string? error) =>
        TryValidate(
            contacts,
            Array.Empty<VendorServiceOfferingInput>(),
            Array.Empty<VendorLinkInput>(),
            out error);

    private static bool TryValidate(
        IReadOnlyList<VendorContactInput> contacts,
        IReadOnlyList<VendorServiceOfferingInput> offerings,
        IReadOnlyList<VendorLinkInput> links,
        out string? error,
        bool allowChildIds = false) =>
        VendorDirectoryAggregateValidation.TryNormalizeCreateOrUpdate(
            WellKnownDepartmentIds.Events,
            "Acme",
            "Venue",
            null,
            null,
            null,
            VendorStatuses.Active,
            contacts,
            offerings,
            links,
            allowChildIds,
            out _,
            out error);

    private static Vendor NewVendor() =>
        new(
            Guid.NewGuid(),
            "Acme",
            "Venue",
            null,
            null,
            null,
            VendorStatuses.Active,
            Guid.NewGuid(),
            Now,
            Guid.NewGuid(),
            WellKnownDepartmentIds.Events);

    private static VendorContactInput Contact(Guid? id, string name, bool isPrimary = false) =>
        new(id, name, null, null, null, isPrimary);

    private static VendorServiceOfferingInput Offering(Guid? id, string name) =>
        new(id, name, null);

    private static VendorLinkInput Link(Guid? id, string type) =>
        new(id, type, "https://example.com/");
}
