using Microsoft.AspNetCore.Http;
using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Files.Api;

/// <summary>
/// Boundary for the authentication owner's external-subject-to-local-employee handoff.
/// The Files module receives only the resolved local employee identifier.
/// </summary>
public interface IEmployeeIdentityHandoff
{
    bool TryGetExternalSubject(HttpContext httpContext, out ExternalIdentitySubject subject);
}
