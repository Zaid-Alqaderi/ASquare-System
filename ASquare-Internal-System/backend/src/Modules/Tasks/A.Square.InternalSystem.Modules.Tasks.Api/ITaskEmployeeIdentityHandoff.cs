using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Tasks.Api;

/// <summary>
/// Boundary supplied by the authentication owner. The task module only receives an external subject.
/// </summary>
public interface ITaskEmployeeIdentityHandoff
{
    bool TryGetExternalSubject(HttpContext httpContext, out ExternalIdentitySubject subject);
}
