namespace A.Square.InternalSystem.Notes.Application;

public static class NotesAuditCodes
{
    public const string ModuleCode = "Notes";
    public const string ResourceType = "PersonalNote";
    public static readonly IReadOnlySet<string> Actions = new HashSet<string>(StringComparer.Ordinal)
    {
        "NoteCreated", "NoteUpdated", "NoteArchived", "NoteRestored",
    };
}
