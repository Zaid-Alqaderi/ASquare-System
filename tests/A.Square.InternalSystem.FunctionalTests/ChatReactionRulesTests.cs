using A.Square.InternalSystem.Chat.Domain;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class ChatReactionRulesTests
{
    [Theory]
    [InlineData("like")]
    [InlineData("love")]
    [InlineData("👍")]
    [InlineData("❤️")]
    [InlineData("😂")]
    [InlineData("👍🏽")]
    [InlineData("👨‍👩‍👧‍👦")]
    [InlineData("🏳️‍🌈")]
    [InlineData("🇯🇴")]
    [InlineData("☕")]
    [InlineData("©️")]
    public void Accepts_legacy_names_and_single_emoji(string reaction) =>
        Assert.True(ChatReactionRules.IsAllowed(reaction));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("smile")]
    [InlineData("a")]
    [InlineData("1")]
    [InlineData("<b>")]
    [InlineData("👍 ")]
    [InlineData("👍👍")]
    [InlineData("👍a")]
    [InlineData("é")]
    [InlineData("‍")]
    [InlineData("️")]
    [InlineData("\uD83D")]
    [InlineData("👨‍👩‍👧‍👦👨‍👩‍👧‍👦")]
    public void Rejects_text_markup_blanks_and_more_than_one_emoji(string? reaction) =>
        Assert.False(ChatReactionRules.IsAllowed(reaction));
}
