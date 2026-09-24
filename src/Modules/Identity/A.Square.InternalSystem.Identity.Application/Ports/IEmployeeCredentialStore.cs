using A.Square.InternalSystem.Identity.Domain.Credentials;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IEmployeeCredentialStore
{
    Task AddAsync(EmployeeCredential credential, CancellationToken cancellationToken);
    Task<EmployeeCredential?> GetActiveByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken);
}
