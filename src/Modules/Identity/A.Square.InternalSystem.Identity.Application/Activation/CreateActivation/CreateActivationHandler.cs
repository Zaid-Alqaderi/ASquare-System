using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Activation;

namespace A.Square.InternalSystem.Identity.Application.Activation.CreateActivation;

public sealed record CreateActivationCommand(Guid EmployeeId);

public sealed record CreateActivationResult(Guid ActivationId, string Token);

public interface ICreateActivation
{
    Task<IdentityResult<CreateActivationResult>> ExecuteAsync(
        CreateActivationCommand command,
        CancellationToken cancellationToken);
}

public sealed class CreateActivationHandler(
    IEmployeeStore employees,
    IEmployeeActivationStore activations,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : ICreateActivation
{
    public async Task<IdentityResult<CreateActivationResult>> ExecuteAsync(
        CreateActivationCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<CreateActivationResult>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status != Domain.Employees.EmployeeStatus.Pending)
        {
            return IdentityResult<CreateActivationResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "Activation can only be created for a pending employee.");
        }

        var now = timeProvider.GetUtcNow();
        await activations.InvalidateOutstandingAsync(employee.Id, now, cancellationToken);
        var token = tokens.Generate();
        var activation = new EmployeeActivation
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            TokenHash = tokens.Hash(token),
            CreatedAt = now,
            ExpiresAt = now.Add(IdentityDurations.Activation),
        };
        await activations.AddAsync(activation, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<CreateActivationResult>.Success(new CreateActivationResult(activation.Id, token));
    }
}
