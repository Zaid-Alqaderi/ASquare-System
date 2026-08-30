namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface ISubmissionTempSpoolFactory
{
    ISubmissionTempSpool Create(SubmissionRouteKind routeKind);
}
