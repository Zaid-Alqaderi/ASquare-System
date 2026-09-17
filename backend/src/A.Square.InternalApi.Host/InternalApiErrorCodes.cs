namespace A.Square.InternalApi.Host;

internal static class InternalApiErrorCodes
{
    internal const string Validation = "validation_failed";
    internal const string AuthenticationRequired = "authentication_required";
    internal const string Forbidden = "forbidden";
    internal const string NotFound = "not_found";
    internal const string DependencyUnavailable = "dependency_unavailable";
    internal const string Unexpected = "unexpected_error";
}
