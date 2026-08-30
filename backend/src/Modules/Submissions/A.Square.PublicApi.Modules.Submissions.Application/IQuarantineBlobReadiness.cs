namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface IQuarantineBlobReadiness
{
    bool IsPrivateContainerVerified { get; }

    void Clear();
}
