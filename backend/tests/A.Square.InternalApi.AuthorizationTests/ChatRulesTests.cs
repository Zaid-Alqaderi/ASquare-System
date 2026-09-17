using A.Square.InternalApi.Modules.Chat.Domain;

namespace A.Square.InternalApi.AuthorizationTests;

public sealed class ChatRulesTests
{
    [Fact]
    public void Direct_pair_is_canonical_and_rejects_self_conversation()
    {
        var first = new ChatParticipant(Guid.Parse("00000000-0000-0000-0000-000000000002"), Guid.Parse("00000000-0000-0000-0000-000000000002"));
        var second = new ChatParticipant(Guid.Parse("00000000-0000-0000-0000-000000000001"), Guid.Parse("00000000-0000-0000-0000-000000000001"));

        var pair = ChatPairKey.Canonicalize(first, second);

        Assert.Equal(second, pair.First);
        Assert.Equal(first, pair.Second);
        Assert.Throws<ArgumentException>(() => ChatPairKey.Canonicalize(first, first));
    }

    [Fact]
    public void Message_body_normalizes_line_endings_and_allows_attachment_only()
    {
        Assert.Equal("one\ntwo", ChatMessageRules.NormalizeBody("one\r\ntwo", false));
        Assert.Null(ChatMessageRules.NormalizeBody(null, true));
        Assert.Throws<ArgumentException>(() => ChatMessageRules.NormalizeBody(null, false));
    }

    [Fact]
    public void Edit_delete_window_requires_sender_and_fifteen_minutes()
    {
        var actor = new ChatParticipant(Guid.NewGuid(), Guid.NewGuid());
        var other = new ChatParticipant(Guid.NewGuid(), Guid.NewGuid());
        var created = DateTimeOffset.UtcNow;

        Assert.True(ChatMessageRules.MayEditOrDelete(actor, actor, created, created.AddMinutes(15)));
        Assert.False(ChatMessageRules.MayEditOrDelete(other, actor, created, created.AddMinutes(1)));
        Assert.False(ChatMessageRules.MayEditOrDelete(actor, actor, created, created.AddMinutes(15).AddTicks(1)));
    }

    [Fact]
    public void Group_title_and_member_rules_are_bounded()
    {
        Assert.Equal("Project team", ChatConversationRules.NormalizeGroupTitle(" Project team "));
        Assert.Throws<ArgumentException>(() => ChatConversationRules.NormalizeGroupTitle("\n"));

        var member = new ChatParticipant(Guid.NewGuid(), Guid.NewGuid());
        Assert.Single(ChatConversationRules.DistinctMembers([member]));
        Assert.Throws<ArgumentException>(() => ChatConversationRules.DistinctMembers([member, member]));
    }
}
