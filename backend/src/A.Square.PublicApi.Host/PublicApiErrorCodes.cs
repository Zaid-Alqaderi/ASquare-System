namespace A.Square.PublicApi.Host;

internal static class PublicApiErrorCodes
{
    public const string NotFound = "ASQ-NOT-FOUND";
    public const string Validation = "ASQ-VALIDATION";
    public const string FileTooLarge = "ASQ-FILE-TOO-LARGE";
    public const string Unexpected = "ASQ-UNEXPECTED";
    public const string DependencyUnavailable = "ASQ-DEPENDENCY-UNAVAILABLE";
}
