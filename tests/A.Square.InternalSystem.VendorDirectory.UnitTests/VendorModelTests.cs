using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.VendorDirectory.Domain;

namespace A.Square.InternalSystem.VendorDirectory.UnitTests;

public sealed class VendorModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 18, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(VendorStatuses.Active)]
    [InlineData(VendorStatuses.Inactive)]
    public void Vendor_accepts_only_supported_statuses(string status)
    {
        var vendor = NewVendor(status);

        Assert.Equal(status, vendor.Status);
    }

    [Theory]
    [InlineData("Archived")]
    [InlineData("active")]
    [InlineData("")]
    public void Vendor_rejects_unsupported_statuses(string status) =>
        Assert.Throws<ArgumentException>(() => NewVendor(status));

    [Fact]
    public void ApplyHeader_rejects_unsupported_status()
    {
        var vendor = NewVendor();

        Assert.Throws<ArgumentException>(() => vendor.ApplyHeader(
            "Acme", "Venue", null, null, null, "Archived", Now.AddMinutes(1)));
    }

    [Fact]
    public void Vendor_requires_an_owning_department()
    {
        Assert.Throws<ArgumentException>(() => new Vendor(
            Guid.NewGuid(), "Acme", "Venue", null, null, null,
            VendorStatuses.Active, Guid.NewGuid(), Now, Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void Vendor_retains_its_owning_department()
    {
        var vendor = NewVendor();

        Assert.Equal(WellKnownDepartmentIds.Events, vendor.OwningDepartmentId);
    }

    [Fact]
    public void Archive_sets_timestamp_and_actor_as_a_pair()
    {
        var vendor = NewVendor();
        var actor = Guid.NewGuid();
        var archivedAt = Now.AddMinutes(1);

        Assert.True(vendor.TryArchive(actor, archivedAt));
        Assert.True(vendor.IsArchived);
        Assert.Equal(archivedAt, vendor.ArchivedAt);
        Assert.Equal(actor, vendor.ArchivedByEmployeeId);
        Assert.Equal(archivedAt, vendor.UpdatedAt);
        Assert.False(vendor.TryArchive(Guid.NewGuid(), archivedAt.AddMinutes(1)));
    }

    [Fact]
    public void Restore_clears_archive_pair_and_preserves_business_status()
    {
        var vendor = NewVendor(VendorStatuses.Inactive);
        vendor.TryArchive(Guid.NewGuid(), Now.AddMinutes(1));

        Assert.True(vendor.TryRestore(Now.AddMinutes(2)));
        Assert.False(vendor.IsArchived);
        Assert.Null(vendor.ArchivedAt);
        Assert.Null(vendor.ArchivedByEmployeeId);
        Assert.Equal(VendorStatuses.Inactive, vendor.Status);
        Assert.Equal(Now.AddMinutes(2), vendor.UpdatedAt);
        Assert.False(vendor.TryRestore(Now.AddMinutes(3)));
    }

    [Fact]
    public void Archived_vendor_cannot_be_updated()
    {
        var vendor = NewVendor();
        vendor.TryArchive(Guid.NewGuid(), Now.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(() => vendor.ApplyHeader(
            "Changed", "Venue", null, null, null, VendorStatuses.Active, Now.AddMinutes(2)));
    }

    [Fact]
    public void Contact_soft_remove_is_idempotent_and_clears_primary()
    {
        var contact = new VendorContact(
            Guid.NewGuid(), Guid.NewGuid(), "Ada", null, null, null, true, Now);
        var removedAt = Now.AddMinutes(1);

        Assert.True(contact.IsActive);
        contact.SoftRemove(removedAt);
        contact.SoftRemove(Now.AddMinutes(2));

        Assert.False(contact.IsActive);
        Assert.Equal(removedAt, contact.RemovedAt);
        Assert.Equal(removedAt, contact.UpdatedAt);
        Assert.False(contact.IsPrimary);
    }

    [Fact]
    public void Offering_and_link_soft_remove_are_idempotent()
    {
        var vendorId = Guid.NewGuid();
        var offering = new VendorServiceOffering(Guid.NewGuid(), vendorId, "Catering", null, Now);
        var link = new VendorLink(Guid.NewGuid(), vendorId, "Website", "https://example.com/", Now);
        var removedAt = Now.AddMinutes(1);

        Assert.True(offering.IsActive);
        Assert.True(link.IsActive);
        offering.SoftRemove(removedAt);
        link.SoftRemove(removedAt);
        offering.SoftRemove(Now.AddMinutes(2));
        link.SoftRemove(Now.AddMinutes(2));

        Assert.False(offering.IsActive);
        Assert.False(link.IsActive);
        Assert.Equal(removedAt, offering.RemovedAt);
        Assert.Equal(removedAt, link.RemovedAt);
    }

    private static Vendor NewVendor(string status = VendorStatuses.Active) =>
        new(
            Guid.NewGuid(),
            "Acme",
            "Venue",
            null,
            null,
            null,
            status,
            Guid.NewGuid(),
            Now,
            Guid.NewGuid(),
            WellKnownDepartmentIds.Events);
}
