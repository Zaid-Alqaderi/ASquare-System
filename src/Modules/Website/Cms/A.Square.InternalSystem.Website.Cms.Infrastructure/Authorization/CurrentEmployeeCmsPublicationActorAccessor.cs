using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Website.Cms.Application;
using A.Square.InternalSystem.Website.Cms.Application.Ports;
using A.Square.InternalSystem.Website.Cms.Domain;

namespace A.Square.InternalSystem.Website.Cms.Infrastructure.Authorization;

/// <summary>
/// Stamps CMS publication events from the authenticated local employee.
/// Actor columns remain Entra-shaped; employees use <see cref="InternalPublicationActor.LocalTenantId"/>
/// with object id = employee id until columns are renamed.
/// </summary>
public sealed class CurrentEmployeeCmsPublicationActorAccessor(
    ICurrentEmployeeAccessor currentEmployeeAccessor) : ICmsPublicationActorAccessor
{
    public async ValueTask<CmsPublicationActor> GetActorAsync(CancellationToken cancellationToken = default)
    {
        var employee = await currentEmployeeAccessor.GetAsync(cancellationToken);
        if (employee is null)
        {
            throw new CmsActorAccessException(CmsErrorCodes.Unauthorized, "Authentication required.");
        }

        if (!CmsContentAccess.CanAccessWebsiteContent(employee))
        {
            throw new CmsActorAccessException(CmsErrorCodes.Forbidden, "Website content editing requires CEO, global Administration or a granted CMS permission.");
        }

        return new CmsPublicationActor(
            InternalPublicationActor.LocalTenantId,
            employee.EmployeeId,
            Guid.NewGuid());
    }
}

public sealed class CmsActorAccessException(string errorCode, string detail) : Exception(detail)
{
    public string ErrorCode { get; } = errorCode;
}
