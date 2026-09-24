namespace A.Square.InternalSystem.Turnstile;

internal sealed class UnconfiguredTurnstileVerifier : ITurnstileVerifier
{
    public Task<TurnstileVerificationOutcome> VerifyAsync(
        string token,
        string? remoteIp,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(TurnstileVerificationOutcome.Unavailable);
}
