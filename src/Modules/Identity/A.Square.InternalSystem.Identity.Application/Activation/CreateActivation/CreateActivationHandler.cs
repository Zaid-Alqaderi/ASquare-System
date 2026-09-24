using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Activation;
using A.Square.InternalSystem.Organization.Domain;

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
    IEmployeeDirectory employees,
    IEmployeeActivationStore activations,
    IIdentityUnitOfWork unitOfWork,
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

        if (employee.Status != EmploymentStatus.PendingOnboarding)
        {
            return IdentityResult<CreateActivationResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "Activation can only be created for a pending employee.");
        }

        var now = timeProvider.GetUtcNow();
        var lastSentAt = await activations.GetLatestCreatedAtAsync(employee.EmployeeId, cancellationToken);
        if (lastSentAt is not null && lastSentAt.Value.Add(IdentityDurations.ActivationResend) > now)
        {
            return IdentityResult<CreateActivationResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "An activation email was already sent. Try again in 5 minutes.");
        }

        await activations.InvalidateOutstandingAsync(employee.EmployeeId, now, cancellationToken);
        var token = tokens.Generate();
        var activation = new EmployeeActivation
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.EmployeeId,
            TokenHash = tokens.Hash(token),
            CreatedAt = now,
            ExpiresAt = now.Add(IdentityDurations.Activation),
        };
        await activations.AddAsync(activation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            await activationEmail.SendAsync(
                employee.WorkEmail,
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
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityResult<CreateActivationResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "The activation email could not be sent. Try again.");
        }

        return IdentityResult<CreateActivationResult>.Success(new CreateActivationResult(activation.Id));
    }
}
