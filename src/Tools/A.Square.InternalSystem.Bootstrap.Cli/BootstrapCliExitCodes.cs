using A.Square.InternalSystem.Employment.Application;

namespace A.Square.InternalSystem.Bootstrap.Cli;

internal static class BootstrapCliExitCodes
{
    internal static int Map(CompanyBootstrapOutcomeKind outcome) => outcome switch
    {
        CompanyBootstrapOutcomeKind.Success => 0,
        CompanyBootstrapOutcomeKind.ValidationFailed => 2,
        CompanyBootstrapOutcomeKind.DriftConflict => 3,
        CompanyBootstrapOutcomeKind.EnvironmentRefused => 4,
        CompanyBootstrapOutcomeKind.LockBusy => 5,
        CompanyBootstrapOutcomeKind.PartialCompletion => 6,
        _ => 1,
    };
}
