using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Activation;

namespace A.Square.InternalSystem.Identity.Application.Activation.CreateActivation;

public sealed record CreateActivationCommand(Guid EmployeeId);

public sealed record CreateActivationResult(Guid ActivationId);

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
    IActivationUrlBuilder activationUrls,
    IActivationEmailSender activationEmail,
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
        var lastSentAt = await activations.GetLatestCreatedAtAsync(employee.Id, cancellationToken);
        if (lastSentAt is not null && lastSentAt.Value.Add(IdentityDurations.ActivationResend) > now)
        {
            return IdentityResult<CreateActivationResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "An activation email was already sent. Try again in 5 minutes.");
        }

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

        try
        {
            await activationEmail.SendAsync(
                employee.Email,
                activationUrls.Build(token),
                IdentityDurations.Activation,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            activation.ConsumedAt = now;
            await employees.SaveChangesAsync(cancellationToken);
            return IdentityResult<CreateActivationResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "The activation email could not be sent. Try again.");
        }

        return IdentityResult<CreateActivationResult>.Success(new CreateActivationResult(activation.Id));
    }
}
