using System.Net;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Host.DevelopmentIdentity;

/// <summary>
/// Development-only request identity adapter. Resolves an active employee by employee number from a
/// single loopback header value. Failures are indistinguishable (unauthenticated). Removable with
/// the rest of <c>DevelopmentIdentity</c>.
/// </summary>
internal sealed class DevelopmentExternalRequestIdentityAccessor(
    IHttpContextAccessor httpContextAccessor,
    IOptions<DevelopmentIdentityOptions> options,
    InternalSystemDbContext database) : IExternalRequestIdentityAccessor
{
    private static readonly ExternalRequestIdentity Anonymous = new(false, null, null, null);

    public async ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            return Anonymous;
        }

        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null)
        {
            return Anonymous;
        }

        var remoteAddress = httpContext.Connection.RemoteIpAddress;
        if (!IsLoopbackOrInProcessLocal(httpContext.Connection))
        {
            return Anonymous;
        }

        var headerName = settings.EmployeeNumberHeaderName;
        if (string.IsNullOrWhiteSpace(headerName) ||
            !httpContext.Request.Headers.TryGetValue(headerName, out var headerValues) ||
            headerValues.Count != 1)
        {
            return Anonymous;
        }

        var raw = headerValues[0];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Anonymous;
        }

        var employeeNumber = raw.Trim();
        if (!IsWellFormedEmployeeNumber(employeeNumber))
        {
            return Anonymous;
        }

        var employee = await database.Employees
            .AsNoTracking()
            .Where(candidate => candidate.EmployeeNumber == employeeNumber)
            .Select(candidate => new { candidate.Id, candidate.EmploymentStatus })
            .SingleOrDefaultAsync(cancellationToken);

        if (employee is null || employee.EmploymentStatus != EmploymentStatus.Active)
        {
            return Anonymous;
        }

        return new ExternalRequestIdentity(
            true,
            DevelopmentIdentityConstants.Provider,
            null,
            employee.Id.ToString("D"));
    }

    private static bool IsWellFormedEmployeeNumber(string employeeNumber)
    {
        if (employeeNumber.Length is 0 or > 64)
        {
            return false;
        }

        foreach (var character in employeeNumber)
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Kestrel assigns a remote address for real network requests. A null remote address occurs for
    /// in-process hosts (such as TestServer); those are treated as local. Any non-loopback remote
    /// address is rejected.
    /// </summary>
    private static bool IsLoopbackOrInProcessLocal(ConnectionInfo connection)
    {
        if (connection.RemoteIpAddress is not null)
        {
            return IPAddress.IsLoopback(connection.RemoteIpAddress);
        }

        return connection.LocalIpAddress is null || IPAddress.IsLoopback(connection.LocalIpAddress);
    }
}
