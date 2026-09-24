using A.Square.InternalSystem.Identity.Domain.Credentials;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IEmployeeCredentialStore
{
    Task AddAsync(EmployeeCredential credential, CancellationToken cancellationToken);
    Task<EmployeeCredential?> GetActiveByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken);

    /// <summary>Reads the active credential and takes a row lock (<c>FOR UPDATE</c>) for the current transaction.</summary>
    Task<EmployeeCredential?> GetActiveByEmployeeIdForUpdateAsync(Guid employeeId, CancellationToken cancellationToken);
}
