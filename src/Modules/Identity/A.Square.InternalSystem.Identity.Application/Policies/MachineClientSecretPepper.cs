namespace A.Square.InternalSystem.Identity.Application;

public static class MachineClientSecretPepper
{
    public const string ConfigurationKey = "MACHINE_CLIENT_SECRET_PEPPER";

    /// <summary>
    /// Local Development default when <see cref="ConfigurationKey"/> is unset.
    /// Not for production; override with configuration or environment.
    /// </summary>
    public const string DevelopmentDefault = "local-dev-machine-client-secret-pepper";
}
