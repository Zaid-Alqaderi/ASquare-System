using A.Square.InternalSystem.Identity.Application;
using Microsoft.AspNetCore.Http;

namespace A.Square.InternalSystem.Identity.Api;

internal static class WorkerRouteAccess
{
    public static bool IsAllowed(string workerName, PathString path)
    {
        if (path.StartsWithSegments("/internal-api/v1/workers"))
        {
            return IsKnown(workerName);
        }

        if (path.StartsWithSegments("/internal-api/v1/auth")
            || path.StartsWithSegments("/internal-api/v1/activation"))
        {
            return string.Equals(workerName, IdentityWorkers.HumanIdentity, StringComparison.Ordinal);
        }

        if (path.StartsWithSegments("/internal-api/v1/mfa"))
        {
            return string.Equals(workerName, IdentityWorkers.Mfa, StringComparison.Ordinal);
        }

        if (path.StartsWithSegments("/internal-api/v1/machine-clients"))
        {
            return string.Equals(workerName, IdentityWorkers.MachineIdentity, StringComparison.Ordinal);
        }

        return false;
    }

    private static bool IsKnown(string workerName) =>
        string.Equals(workerName, IdentityWorkers.HumanIdentity, StringComparison.Ordinal)
        || string.Equals(workerName, IdentityWorkers.Mfa, StringComparison.Ordinal)
        || string.Equals(workerName, IdentityWorkers.MachineIdentity, StringComparison.Ordinal);
}
