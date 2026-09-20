namespace A.Square.InternalSystem.Chat.Domain;

public enum ChatConversationType
{
    Direct = 1,
    Group = 2,
}

public enum ChatMembershipRole
{
    Owner = 1,
    Administrator = 2,
    Member = 3,
}

public sealed record ChatParticipant(Guid EmployeeId)
{
    public bool IsValid => EmployeeId != Guid.Empty;
}

public static class ChatPairKey
{
    public static (ChatParticipant First, ChatParticipant Second) Canonicalize(ChatParticipant first, ChatParticipant second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (!first.IsValid || !second.IsValid || first == second)
        {
            throw new ArgumentException("A direct conversation requires two distinct valid participants.");
        }

        return Compare(first, second) <= 0
            ? (first, second)
            : (second, first);
    }

    private static int Compare(ChatParticipant first, ChatParticipant second)
    {
        return first.EmployeeId.CompareTo(second.EmployeeId);
    }
}

public static class ChatMessageRules
{
    public const int MaxBodyLength = 4_000;
    public static readonly TimeSpan EditDeleteWindow = TimeSpan.FromMinutes(15);

    public static string? NormalizeBody(string? body, bool hasAttachment)
    {
        if (body is null)
        {
            return hasAttachment ? null : throw new ArgumentException("A message needs text or an attachment.");
        }

        var normalized = body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        if (normalized.Trim().Length == 0 || normalized.Length > MaxBodyLength || normalized.Any(value => value.IsControlExceptNewLine()))
        {
            throw new ArgumentException("Message body is outside the allowed text envelope.");
        }

        return normalized;
    }

    public static bool MayEditOrDelete(
        ChatParticipant actor,
        ChatParticipant sender,
        DateTimeOffset createdAt,
        DateTimeOffset now) =>
        actor == sender && now >= createdAt && now - createdAt <= EditDeleteWindow;
}

public static class ChatAttachmentRules
{
    public const string CleanScanState = "Clean";

    public static bool IsUsable(string? scanState) =>
        string.Equals(scanState, CleanScanState, StringComparison.Ordinal);
}

public static class ChatConversationRules
{
    public const int MaxTitleLength = 160;

    /// <summary>A group must always have its creator plus at least one other active member.</summary>
    public const int MinimumActiveGroupMembers = 2;

    public static string NormalizeGroupTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var normalized = title.Trim();
        if (normalized.Length is 0 or > MaxTitleLength || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Group title is outside the allowed text envelope.", nameof(title));
        }

        return normalized;
    }

    public static IReadOnlyList<ChatParticipant> DistinctMembers(IEnumerable<ChatParticipant> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        var all = members.ToArray();
        var distinct = all.Where(member => member is not null && member.IsValid).Distinct().ToArray();
        if (distinct.Length != all.Length)
        {
            throw new ArgumentException("Group members must be distinct valid employees.", nameof(members));
        }

        return distinct;
    }
}

internal static class ChatCharacterExtensions
{
    public static bool IsControlExceptNewLine(this char value) =>
        char.IsControl(value) && value is not ('\n' or '\t');
}
