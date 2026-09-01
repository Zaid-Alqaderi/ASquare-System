namespace A.Square.InternalSystem.Modules.Tasks.Application;

public sealed class TaskPolicy
{
    /// <summary>
    /// Technical input-safety ceiling; the requirements do not define a business title limit.
    /// </summary>
    public int MaxTitleLength { get; init; } = 255;

    /// <summary>
    /// Technical input-safety ceiling; the requirements do not define a business description limit.
    /// </summary>
    public int MaxDescriptionLength { get; init; } = 4_000;

    public int MaxTimeZoneIdLength { get; init; } = 128;
}
