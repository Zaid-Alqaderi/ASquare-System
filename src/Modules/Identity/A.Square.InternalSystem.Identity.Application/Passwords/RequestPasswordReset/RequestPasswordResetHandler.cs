using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.PasswordReset;

namespace A.Square.InternalSystem.Identity.Application.Passwords.RequestPasswordReset;

public sealed record RequestPasswordResetCommand(string Email);

public sealed record RequestPasswordResetResult(string? Token);

public interface IRequestPasswordReset
{
    Task<IdentityResult<RequestPasswordResetResult>> ExecuteAsync(
        RequestPasswordResetCommand command,
        CancellationToken cancellationToken);
}

public sealed class RequestPasswordResetHandler(
    IEmployeeQueries employeeQueries,
    IEmployeeStore employees,
    IPasswordResetTokenStore resets,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : IRequestPasswordReset
{
    public async Task<IdentityResult<RequestPasswordResetResult>> ExecuteAsync(
        RequestPasswordResetCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Email))
        {
            return IdentityResult<RequestPasswordResetResult>.Success(new RequestPasswordResetResult(null));
        }

        var employee = await employeeQueries.GetByNormalizedEmailAsync(
            IdentityEmail.Normalize(command.Email),
            cancellationToken);
        if (employee is null || employee.Status is Domain.Employees.EmployeeStatus.Pending
                or Domain.Employees.EmployeeStatus.Disabled
                or Domain.Employees.EmployeeStatus.Offboarded)
        {
            return IdentityResult<RequestPasswordResetResult>.Success(new RequestPasswordResetResult(null));
        }

        var now = timeProvider.GetUtcNow();
        await resets.InvalidateOutstandingAsync(employee.Id, now, cancellationToken);
        var token = tokens.Generate();
        await resets.AddAsync(new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            TokenHash = tokens.Hash(token),
            CreatedAt = now,
            ExpiresAt = now.Add(IdentityDurations.PasswordReset),
        }, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<RequestPasswordResetResult>.Success(new RequestPasswordResetResult(token));
    }
}
