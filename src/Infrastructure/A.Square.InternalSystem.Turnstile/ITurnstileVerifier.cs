namespace A.Square.InternalSystem.Turnstile;

public interface ITurnstileVerifier
{
    Task<TurnstileVerificationOutcome> VerifyAsync(
        string token,
        string? remoteIp,
        CancellationToken cancellationToken = default);
}
