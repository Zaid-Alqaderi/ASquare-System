namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface IApplicableOpportunityLookup
{
    Task<ApplicableOpportunity?> FindAsync(string slug, CancellationToken cancellationToken);
}
