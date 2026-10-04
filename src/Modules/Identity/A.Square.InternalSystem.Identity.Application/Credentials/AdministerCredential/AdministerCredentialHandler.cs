using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application.Credentials.RestoreCredential;
using A.Square.InternalSystem.Identity.Application.Credentials.SuspendCredential;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Credentials.AdministerCredential;

public enum AdministerCredentialAction
{
    Suspend = 0,
    Restore = 1,
}

/// <param name="Actor">The signed-in employee asking, resolved from trusted database state for this request (D-035).</param>
/// <param name="TargetEmployeeId">The employee whose credential is suspended or restored.</param>
/// <param name="Action">What the administrator is asking for.</param>
public sealed record AdministerCredentialCommand(
    CurrentEmployeeAuthorizationContext Actor,
    Guid TargetEmployeeId,
    AdministerCredentialAction Action);

public interface IAdministerCredential
{
    Task<IdentityResult> ExecuteAsync(AdministerCredentialCommand command, CancellationToken cancellationToken);
}

/// <summary>
/// Suspends or restores an employee's credential on an administrator's behalf. It applies
/// <see cref="AdministerCredentialAccess"/> and then delegates to the existing credential handlers, which own the
/// state change, the session revocation and the audit event (recorded with the administrator as actor). Every refusal
/// is itself audited as Denied, with the actor, the target and one fixed reason.
/// </summary>
public sealed class AdministerCredentialHandler(
    IEmployeeDirectory employees,
    ISuspendCredential suspendCredential,
    IRestoreCredential restoreCredential,
    IIdentityAuditWriter audit,
    IIdentityUnitOfWork unitOfWork) : IAdministerCredential
{
    public async Task<IdentityResult> ExecuteAsync(
        AdministerCredentialCommand command,
        CancellationToken cancellationToken)
    {
        var actor = command.Actor;
        if (!AdministerCredentialAccess.CanAdminister(actor))
        {
            return await DenyAsync(
                command,
                IdentityAuditCodes.DenialNotAuthorized,
                "Suspending or restoring a credential requires the CEO or a global Administration role.",
                cancellationToken);
        }

        if (actor.EmployeeId == command.TargetEmployeeId)
        {
            return await DenyAsync(
                command,
                IdentityAuditCodes.DenialSelfAction,
                "You cannot suspend or restore your own credential.",
                cancellationToken);
        }

        // Restore is open to Administration for every target, so a locked-out CEO can always be recovered; only
        // suspending the CEO or a global Administration holder is reserved to the CEO.
        if (command.Action == AdministerCredentialAction.Suspend &&
            !AdministerCredentialAccess.IsCeo(actor) &&
            await employees.HoldsActiveRoleAsync(
                command.TargetEmployeeId,
                AdministerCredentialAccess.ProtectedRoleCodes,
                cancellationToken))
        {
            return await DenyAsync(
                command,
                IdentityAuditCodes.DenialProtectedRole,
                "Only the CEO may suspend the CEO or a global Administration holder.",
                cancellationToken);
        }

        return command.Action switch
        {
            AdministerCredentialAction.Suspend => await suspendCredential.ExecuteAsync(
                new SuspendCredentialCommand(command.TargetEmployeeId, actor.EmployeeId),
                cancellationToken),
            AdministerCredentialAction.Restore => await restoreCredential.ExecuteAsync(
                new RestoreCredentialCommand(command.TargetEmployeeId, actor.EmployeeId),
                cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command.Action, "Unknown credential action."),
        };
    }

    private async Task<IdentityResult> DenyAsync(
        AdministerCredentialCommand command,
        string reason,
        string message,
        CancellationToken cancellationToken)
    {
        await audit.RecordAsync(
            new IdentityAuditEvent(
                command.Actor.EmployeeId,
                command.Action == AdministerCredentialAction.Suspend
                    ? IdentityAuditCodes.CredentialSuspended
                    : IdentityAuditCodes.CredentialRestored,
                Denied: true,
                ResourceId: command.TargetEmployeeId,
                DenialReason: reason),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult.Failure(IdentityErrorCodes.Forbidden, message);
    }
}
