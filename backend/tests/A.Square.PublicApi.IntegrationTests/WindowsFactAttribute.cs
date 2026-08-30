namespace A.Square.PublicApi.IntegrationTests;

/// <summary>
/// Skips the test on non-Windows runtimes so Linux runs do not report false Windows evidence.
/// </summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Windows-only contract test.";
        }
    }
}
