namespace A.Square.PublicApi.IntegrationTests;

/// <summary>
/// Skips the test on non-Linux runtimes so Windows runs do not report false Linux evidence.
/// </summary>
public sealed class LinuxFactAttribute : FactAttribute
{
    public LinuxFactAttribute()
    {
        if (!OperatingSystem.IsLinux())
        {
            Skip = "Linux-only contract test.";
        }
    }
}
