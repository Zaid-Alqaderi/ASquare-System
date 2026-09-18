namespace A.Square.InternalSystem.Turnstile;

/// <summary>
/// Non-sensitive Turnstile configuration. The shared secret used to call Cloudflare is
/// intentionally not exposed as a bound property here; it is read directly from
/// configuration at registration time (see <see cref="TurnstileServiceCollectionExtensions"/>)
/// so that no credential-shaped property lives on this options type.
/// </summary>
public sealed class TurnstileOptions
{
    public const string SectionName = "Turnstile";

    public string VerifyUrl { get; set; } = "https://challenges.cloudflare.com/turnstile/v0/siteverify";
}
