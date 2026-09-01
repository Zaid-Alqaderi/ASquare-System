using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Api;

public interface IEmploymentEmployeeIdentityHandoff
{
    bool TryGetExternalSubject(HttpContext httpContext, out ExternalIdentitySubject subject);
}
