namespace A.Square.InternalSystem.Identity.Domain.MachineClients;

/// <summary>
/// What a machine client is for, shown as a tab in the Secret Management UI. Purely a classification: every category
/// authenticates and rotates through the same mechanism (see <see cref="MachineClientCredential"/>).
/// </summary>
public enum MachineClientCategory
{
    /// <summary>Credentials for external services and integrations (the default category).</summary>
    ApiKey,

    /// <summary>Long-lived credentials used by internal workers and services.</summary>
    InternalWorker,

    /// <summary>Long-lived credentials associated with websites and applications.</summary>
    Website,
}
