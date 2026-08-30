namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface ITurnstileVerifier
{
    Task VerifyAsync(
        string token,
        string expectedAction,
        CancellationToken cancellationToken);
}
