using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal static class SpoolStates
{
    public const string Reserved = "Reserved";
    public const string Live = "Live";
    public const string CleanupPending = "CleanupPending";
}

internal static class SpoolFileStates
{
    public const string Reserved = "Reserved";
    public const string Writing = "Writing";
    public const string Closed = "Closed";
}

internal static class SpoolRouteKinds
{
    public const string Career = "Career";
    public const string Service = "Service";

    public static string From(SubmissionRouteKind routeKind) => routeKind switch
    {
        SubmissionRouteKind.CareerApplication => Career,
        SubmissionRouteKind.ServiceRequest => Service,
        _ => throw new InvalidOperationException("The submission route kind is not supported by the spool ledger."),
    };

    public static long ReservedBytes(SubmissionRouteKind routeKind) => routeKind switch
    {
        SubmissionRouteKind.CareerApplication => SqliteSpoolConstants.CareerReservedBytes,
        SubmissionRouteKind.ServiceRequest => SqliteSpoolConstants.ServiceReservedBytes,
        _ => throw new InvalidOperationException("The submission route kind is not supported by the spool ledger."),
    };

    public static int MaxFiles(SubmissionRouteKind routeKind) => routeKind switch
    {
        SubmissionRouteKind.CareerApplication => SqliteSpoolConstants.CareerMaxFiles,
        SubmissionRouteKind.ServiceRequest => SqliteSpoolConstants.ServiceMaxFiles,
        _ => throw new InvalidOperationException("The submission route kind is not supported by the spool ledger."),
    };
}
