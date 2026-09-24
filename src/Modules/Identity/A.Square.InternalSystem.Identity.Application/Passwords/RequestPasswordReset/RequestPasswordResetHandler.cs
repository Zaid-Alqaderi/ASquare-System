using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.PasswordReset;

namespace A.Square.InternalSystem.Identity.Application.Passwords.RequestPasswordReset;

public sealed record RequestPasswordResetCommand(string Email);

public interface IRequestPasswordReset
{
    Task<IdentityResult> ExecuteAsync(
        RequestPasswordResetCommand command,
        CancellationToken cancellationToken);
}

public sealed class RequestPasswordResetHandler(
    IEmployeeQueries employeeQueries,
    IEmployeeStore employees,
    IPasswordResetTokenStore resets,
    ISecureTokenGenerator tokens,
    IPasswordResetUrlBuilder resetUrls,
    IPasswordResetEmailSender resetEmail,
    TimeProvider timeProvider) : IRequestPasswordReset
{
    public async Task<IdentityResult> ExecuteAsync(
        RequestPasswordResetCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Email))
        {
            return IdentityResult.Success();
        }

        var employee = await employeeQueries.GetByNormalizedEmailAsync(
            IdentityEmail.Normalize(command.Email),
            cancellationToken);
        if (employee is null || employee.Status is Domain.Employees.EmployeeStatus.Pending
                or Domain.Employees.EmployeeStatus.Disabled
                or Domain.Employees.EmployeeStatus.Offboarded)
        {
            return IdentityResult.Success();
        }

        var now = timeProvider.GetUtcNow();
        await resets.InvalidateOutstandingAsync(employee.Id, now, cancellationToken);
        var token = tokens.Generate();
        var reset = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            TokenHash = tokens.Hash(token),
            CreatedAt = now,
            ExpiresAt = now.Add(IdentityDurations.PasswordReset),
        };
        await resets.AddAsync(reset, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);

        try
        {
            await resetEmail.SendAsync(
                employee.Email,
                resetUrls.Build(token),
                IdentityDurations.PasswordReset,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            reset.ConsumedAt = now;
            await employees.SaveChangesAsync(cancellationToken);
            // Still succeed to avoid account enumeration via email delivery failures.
        }

        return IdentityResult.Success();
    }
}
