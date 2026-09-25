using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Activation.CreateActivation;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.EmploymentPortal.Infrastructure;

internal sealed class IdentityActivationDispatcher(
    ICreateActivation createActivation,
    ILogger<IdentityActivationDispatcher> logger) : IEmploymentPortalActivationDispatcher
{
    public async Task<EmploymentPortalActivationResult> SendAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await createActivation.ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken);
            if (result.Succeeded)
            {
                return new EmploymentPortalActivationResult(EmploymentPortalActivationOutcome.Sent);
            }

            var error = result.Error!;
            if (error.Code == IdentityErrorCodes.NotFound)
            {
                return new EmploymentPortalActivationResult(EmploymentPortalActivationOutcome.NotFound);
            }

            logger.LogWarning(
                "Activation e-mail for employee {EmployeeId} was not sent: {ErrorCode}",
                employeeId,
                error.Code);
            return new EmploymentPortalActivationResult(EmploymentPortalActivationOutcome.Rejected, error.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Activation e-mail for employee {EmployeeId} failed unexpectedly.", employeeId);
            return new EmploymentPortalActivationResult(
                EmploymentPortalActivationOutcome.Failed,
                "The activation email could not be sent. Try again.");
        }
    }
}
