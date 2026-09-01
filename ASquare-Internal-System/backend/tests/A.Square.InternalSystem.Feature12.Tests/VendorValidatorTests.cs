using A.Square.InternalSystem.Modules.Vendors.Application;

namespace A.Square.InternalSystem.Feature12.Tests;

public sealed class VendorValidatorTests
{
    [Fact]
    public void Vendor_links_require_https_and_primary_contacts_are_unique()
    {
        var validator = new VendorValidator(new VendorPolicy());
        var contacts = new[]
        {
            new VendorContactInput(null, "Primary one", null, null, null, true),
            new VendorContactInput(null, "Primary two", null, null, null, true),
        };

        Assert.Throws<VendorValidationException>(() => VendorValidator.ValidateAtMostOnePrimary(contacts));
        Assert.Throws<VendorValidationException>(() => validator.ValidateLink(
            new VendorLinkInput(null, "Website", "http://example.com")));
        var link = validator.ValidateLink(new VendorLinkInput(null, "Website", "https://example.com"));
        Assert.StartsWith("https://", link.Url);
    }
}
