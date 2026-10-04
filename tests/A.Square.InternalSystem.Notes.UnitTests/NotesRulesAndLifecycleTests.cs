using A.Square.InternalSystem.Notes.Application;
using A.Square.InternalSystem.Notes.Domain;

namespace A.Square.InternalSystem.Notes.UnitTests;

public sealed class NotesRulesAndLifecycleTests
{
    [Fact]
    public void Note_content_is_canonicalized_and_bounded()
    {
        Assert.True(NotesRules.TryNormalize("  Title ", " Body\n", out var title, out var body, out _));
        Assert.Equal("Title", title);
        Assert.Equal("Body", body);
        Assert.False(NotesRules.TryNormalize("", "Body", out _, out _, out _));
        Assert.False(NotesRules.TryNormalize("Title", new string('x', NotesRules.BodyMax + 1), out _, out _, out _));
    }

    [Fact]
    public void Archive_and_restore_are_idempotent_and_archive_blocks_editing()
    {
        var now = DateTimeOffset.UtcNow;
        var note = new PersonalNote(Guid.NewGuid(), Guid.NewGuid(), "Title", "Body", now, Guid.NewGuid());
        Assert.True(note.Archive(now.AddMinutes(1)));
        Assert.False(note.Archive(now.AddMinutes(2)));
        Assert.Throws<InvalidOperationException>(() => note.Edit("Changed", "Changed", now.AddMinutes(2)));
        Assert.True(note.Restore(now.AddMinutes(3)));
        Assert.False(note.Restore(now.AddMinutes(4)));
        note.Edit("Changed", "Changed", now.AddMinutes(5));
        Assert.Equal("Changed", note.Title);
    }
}
