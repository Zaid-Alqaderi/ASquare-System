namespace A.Square.InternalSystem.MeetingDetails.Application;

public static class MeetingDetailsJsonPropertyAllowlists
{
    public static readonly HashSet<string> NoteBody = new(StringComparer.Ordinal)
    {
        "content",
    };

    public static readonly HashSet<string> DiscussionPointBody = new(StringComparer.Ordinal)
    {
        "content",
    };

    public static readonly HashSet<string> DecisionBody = new(StringComparer.Ordinal)
    {
        "content",
    };

    public static readonly HashSet<string> ActionItemBody = new(StringComparer.Ordinal)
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

    public static bool TryValidateCollectionCap(int currentCount, string collectionLabel, out string? error)
    {
        error = null;
        if (currentCount >= MeetingDetailsFieldNormalization.MaxActiveChildrenPerCollection)
        {
            error =
                $"{collectionLabel} must not contain more than {MeetingDetailsFieldNormalization.MaxActiveChildrenPerCollection} items.";
            return false;
        }

        return true;
    }
}
