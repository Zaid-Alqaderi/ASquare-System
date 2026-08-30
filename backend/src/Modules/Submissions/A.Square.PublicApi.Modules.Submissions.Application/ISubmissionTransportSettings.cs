using A.Square.PublicApi.Modules.Submissions.Domain;

namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface ISubmissionTransportSettings
{
    long CareerRequestLimitBytes { get; }

    long ServiceRequestLimitBytes { get; }

    int MaxBoundaryLength { get; }

    int MaxHeaderCount { get; }

    int MaxFieldCount { get; }

    int MaxScalarFieldBytes { get; }
}
