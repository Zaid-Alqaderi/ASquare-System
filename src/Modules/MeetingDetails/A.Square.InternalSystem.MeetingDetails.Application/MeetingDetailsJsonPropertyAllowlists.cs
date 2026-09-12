namespace A.Square.InternalSystem.MeetingDetails.Application;

public static class MeetingDetailsJsonPropertyAllowlists
{
    public static readonly HashSet<string> CreateBody = new(StringComparer.Ordinal)
    {
        "summary",
        "additionalNotes",
        "discussionPoints",
        "decisions",
        "actionItems",
    };

    public static readonly HashSet<string> PatchBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "summary",
        "additionalNotes",
        "discussionPoints",
        "decisions",
        "actionItems",
    };

    public static readonly HashSet<string> DiscussionPointItem = new(StringComparer.Ordinal)
    {
        "content",
    };

    public static readonly HashSet<string> DecisionItem = new(StringComparer.Ordinal)
    {
        "content",
    };

    public static readonly HashSet<string> ActionItemItem = new(StringComparer.Ordinal)
    {
        "description",
        "ownerEmployeeId",
        "dueDate",
    };
}

public static class MeetingDetailsAggregateValidation
{
    public const string ParentIneligibleDetail =
        "Parent calendar entry is not eligible for meeting details.";

    public const string OwnerMustBeActiveDetail =
        "Action-item owner must reference an active employee.";

    public const string EmptyAggregateDetail =
        "Meeting details must contain at least one of summary, additional notes, discussion points, decisions, or action items.";

    public static bool HasNonEmptyContent(
        string? summary,
        string? additionalNotes,
        int discussionCount,
        int decisionCount,
        int actionItemCount) =>
        summary is not null ||
        additionalNotes is not null ||
        discussionCount > 0 ||
        decisionCount > 0 ||
        actionItemCount > 0;

    public static bool TryValidateCollectionCap(int count, string collectionLabel, out string? error)
    {
        error = null;
        if (count > MeetingDetailsFieldNormalization.MaxActiveChildrenPerCollection)
        {
            error =
                $"{collectionLabel} must not contain more than {MeetingDetailsFieldNormalization.MaxActiveChildrenPerCollection} items.";
            return false;
        }

        return true;
    }
}
