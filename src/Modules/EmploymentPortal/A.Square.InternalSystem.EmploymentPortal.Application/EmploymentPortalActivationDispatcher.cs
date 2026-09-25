namespace A.Square.InternalSystem.EmploymentPortal.Application;

public enum EmploymentPortalActivationOutcome
{
    Sent,
    NotFound,
    Rejected,
    Failed,
}

public sealed record EmploymentPortalActivationResult(EmploymentPortalActivationOutcome Outcome, string? Detail = null);

/// <summary>
/// Sends the account-activation e-mail for an employee. Employment Portal owns the trigger (a new employee is created
/// as <c>PendingOnboarding</c>); Identity owns the activation token and the e-mail itself.
/// </summary>
public interface IEmploymentPortalActivationDispatcher
{
    /// <summary>Never throws for delivery or persistence failures; they are reported as <see cref="EmploymentPortalActivationOutcome.Failed"/>.</summary>
    Task<EmploymentPortalActivationResult> SendAsync(Guid employeeId, CancellationToken cancellationToken = default);
}
