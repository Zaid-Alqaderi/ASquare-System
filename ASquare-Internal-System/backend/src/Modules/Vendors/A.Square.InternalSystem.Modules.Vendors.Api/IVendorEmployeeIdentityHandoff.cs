using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Vendors.Api;

public interface IVendorEmployeeIdentityHandoff
{
    bool TryGetExternalSubject(HttpContext httpContext, out ExternalIdentitySubject subject);
}
