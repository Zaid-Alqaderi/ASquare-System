using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Vendors.Domain;
using A.Square.InternalSystem.Modules.Vendors.Infrastructure;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Feature12.Tests;

public sealed class VendorModelTests
{
    [Fact]
    public void Vendor_model_maps_normalized_children_and_primary_contact_constraint()
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql("Host=unused;Database=unused;Username=unused;Password=unused")
            .Options;
        using var dbContext = new InternalSystemDbContext(
            options,
            [new FoundationEntityModelContributor(), new VendorEntityModelContributor()]);

        Assert.Equal("vendors", dbContext.Model.FindEntityType(typeof(Vendor))?.GetTableName());
        Assert.Equal("vendor_contacts", dbContext.Model.FindEntityType(typeof(VendorContact))?.GetTableName());
        Assert.Equal("vendor_service_offerings", dbContext.Model.FindEntityType(typeof(VendorServiceOffering))?.GetTableName());
        Assert.Equal("vendor_links", dbContext.Model.FindEntityType(typeof(VendorLink))?.GetTableName());

        var contactEntity = dbContext.Model.FindEntityType(typeof(VendorContact));
        Assert.Contains(contactEntity!.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([nameof(VendorContact.VendorId)]));
    }

    [Fact]
    public void Vendor_archive_and_restore_preserve_the_same_aggregate_identity()
    {
        var now = DateTimeOffset.UtcNow;
        var vendor = new Vendor(
            Guid.NewGuid(),
            "Example vendor",
            "Consulting",
            null,
            null,
            null,
            VendorStatus.Active,
            Guid.NewGuid(),
            now);

        vendor.Archive(Guid.NewGuid(), now.AddMinutes(1));
        vendor.Restore(now.AddMinutes(2));

        Assert.Equal(VendorStatus.Active, vendor.Status);
        Assert.Null(vendor.ArchivedAt);
        Assert.Null(vendor.ArchivedByEmployeeId);
        Assert.Equal(3, vendor.RowVersion);
    }
}
