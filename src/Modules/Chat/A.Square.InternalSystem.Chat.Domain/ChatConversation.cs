using System.Globalization;
using System.Text;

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
    /// <summary>Most distinct people one message can @mention (excluding the sender).</summary>
    public const int MaxMentions = 50;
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

public static class ChatReplyRules
{
    /// <summary>Longest quoted text a reply carries (the quote is resolved at read time, never stored).</summary>
    public const int PreviewLength = 200;

    /// <summary>The target is missing, in another conversation, or not visible to the replier.</summary>
    public const string InvalidTargetErrorCode = "ASQ-CHAT-REPLY-TARGID";
}

public static class ChatReactionRules
{
    /// <summary>Most code points one reaction may have (a family or flag emoji is well under this).</summary>
    public const int MaxLength = 16;

    /// <summary>The original named reactions. Still accepted, and still returned as sent by older clients.</summary>
    public static readonly IReadOnlyList<string> Legacy = ["like", "love", "haha", "wow", "sad", "angry"];

    /// <summary>
    /// A reaction is one of the legacy names, or any single emoji. One per person per message; setting another replaces it.
    /// </summary>
    public static bool IsAllowed(string? reaction) =>
        !string.IsNullOrEmpty(reaction)
        && (Legacy.Contains(reaction, StringComparer.Ordinal) || IsSingleEmoji(reaction));

    /// <summary>
    /// Exactly one user-perceived character made only of symbols, emoji modifiers and joiners. Letters, digits, ASCII, spaces
    /// and controls are never accepted, so this cannot smuggle text or markup into a reaction.
    /// </summary>
    public static bool IsSingleEmoji(string value)
    {
        if (value.Length is 0 or > MaxLength * 2)
        {
            return false;
        }

        var runes = 0;
        var hasSymbol = false;
        foreach (var rune in value.EnumerateRunes())
        {
            runes++;
            if (runes > MaxLength || rune.Value < 0x80 || rune == Rune.ReplacementChar)
            {
                return false;
            }

            switch (Rune.GetUnicodeCategory(rune))
            {
                case UnicodeCategory.OtherSymbol:
                case UnicodeCategory.ModifierSymbol:
                case UnicodeCategory.MathSymbol:
                case UnicodeCategory.OtherPunctuation:
                    hasSymbol = true;
                    break;
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.EnclosingMark:
                    break;
                case UnicodeCategory.Format when rune.Value == 0x200D:
                    break;
                default:
                    return false;
            }
        }

        return hasSymbol && new StringInfo(value).LengthInTextElements == 1;
    }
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

    public const int MaxDescriptionLength = 500;

    public const int MaxNicknameLength = 60;

    /// <summary>An optional group description: trimmed, and blank means none.</summary>
    public static string? NormalizeDescription(string? description)
    {
        var normalized = description?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        if (normalized.Length > MaxDescriptionLength || normalized.Any(static c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
        {
            throw new ArgumentException("Group description is outside the allowed text envelope.", nameof(description));
        }

        return normalized;
    }

    /// <summary>A nickname: trimmed, single line, and blank means "no nickname".</summary>
    public static string? NormalizeNickname(string? nickname)
    {
        var normalized = nickname?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        if (normalized.Length > MaxNicknameLength || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Nickname is outside the allowed text envelope.", nameof(nickname));
        }

        return normalized;
    }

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
