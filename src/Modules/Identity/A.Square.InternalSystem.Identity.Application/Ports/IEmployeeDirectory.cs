using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.Ports;

/// <summary>What Identity may know about an employee. Organization owns everything else about them.</summary>
public sealed record EmployeeIdentityView(
    Guid EmployeeId,
    string WorkEmail,
    string DisplayName,
    EmploymentStatus Status);

/// <summary>
/// Read-only view of Organization's <c>employees</c> (D-028). Identity never writes employment data;
/// the employee id is the JWT <c>sub</c> and the foreign key of every Identity table.
/// </summary>
public interface IEmployeeDirectory
{
    Task<EmployeeIdentityView?> GetByIdAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<EmployeeIdentityView?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the employee currently holds any of the given Organization role codes (an assignment that has not
    /// ended, the same meaning the request resolver gives "active"). Answers a yes or no only; Organization keeps the
    /// assignments themselves.
    /// </summary>
    Task<bool> HoldsActiveRoleAsync(
        Guid employeeId,
        IReadOnlyCollection<string> roleCodes,
        CancellationToken cancellationToken);
}

/// <summary>The unit of work every Identity handler commits through.</summary>
public interface IIdentityUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
