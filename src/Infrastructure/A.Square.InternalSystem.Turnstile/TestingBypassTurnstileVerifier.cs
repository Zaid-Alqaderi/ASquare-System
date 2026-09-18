namespace A.Square.InternalSystem.Turnstile;

internal sealed class TestingBypassTurnstileVerifier : ITurnstileVerifier
{
    public Task<TurnstileVerificationOutcome> VerifyAsync(
        string token,
        string? remoteIp,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(
            string.IsNullOrWhiteSpace(token)
                ? TurnstileVerificationOutcome.Invalid
                : TurnstileVerificationOutcome.Success);
}
