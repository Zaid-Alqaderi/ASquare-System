using System.Security.Claims;
using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Api;
using A.Square.InternalSystem.Modules.Files.Api;
using A.Square.InternalSystem.Modules.Tasks.Api;
using A.Square.InternalSystem.Modules.Vendors.Api;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Temporary host adapter until the authentication owner supplies the production identity-link middleware.
/// Client headers are accepted only with an explicit Development opt-in and are
/// still resolved through the identity-link table as a development subject.
/// </summary>
public sealed class InternalEmployeeIdentityHandoff(
    IHostEnvironment environment,
    IConfiguration configuration) :
    IEmployeeIdentityHandoff,
    ITaskEmployeeIdentityHandoff,
    IEmploymentEmployeeIdentityHandoff,
    IVendorEmployeeIdentityHandoff
{
    private const string DevelopmentEmployeeHeader = "X-ASQ-Employee-Id";
    private const string SubjectClaim = "sub";
    private const string IssuerClaim = "iss";
    private const string TenantClaim = "tid";
    private const string TenantIdClaim = "tenant_id";

    public bool TryGetExternalSubject(HttpContext httpContext, out ExternalIdentitySubject subject)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (httpContext.User.Identity?.IsAuthenticated == true)
        {
            var subjectId = httpContext.User.FindFirstValue(SubjectClaim)
                ?? httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var identityProvider = httpContext.User.FindFirstValue(IssuerClaim)
                ?? httpContext.User.Identity.AuthenticationType;
            var tenantId = httpContext.User.FindFirstValue(TenantClaim)
                ?? httpContext.User.FindFirstValue(TenantIdClaim);

            if (!string.IsNullOrWhiteSpace(subjectId)
                && !string.IsNullOrWhiteSpace(identityProvider))
            {
                subject = new ExternalIdentitySubject(identityProvider, tenantId, subjectId);
                return true;
            }
        }

        if (environment.IsDevelopment()
            && configuration.GetValue<bool>("Authentication:AllowDevelopmentHeaderIdentity")
            && Guid.TryParse(httpContext.Request.Headers[DevelopmentEmployeeHeader].ToString(), out var employeeId))
        {
            subject = new ExternalIdentitySubject("development", null, employeeId.ToString("D"));
            return true;
        }

        subject = default!;
        return false;
    }
}
