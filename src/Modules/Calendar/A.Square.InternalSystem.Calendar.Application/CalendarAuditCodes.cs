namespace A.Square.InternalSystem.Calendar.Application;

public static class CalendarAuditCodes
{
    public const string ModuleCode = "Calendar";
    public const string ResourceType = "CalendarEntry";
    public const int SnapshotSchemaVersion = 1;

    public const string CalendarEntryCreated = "CalendarEntryCreated";
    public const string CalendarEntryCreateDenied = "CalendarEntryCreateDenied";
    public const string CalendarEntryUpdated = "CalendarEntryUpdated";
    public const string CalendarEntryCancelled = "CalendarEntryCancelled";
    public const string CalendarEntryArchived = "CalendarEntryArchived";
    public const string CalendarEntryRestored = "CalendarEntryRestored";
    public const string CalendarParticipantsChanged = "CalendarParticipantsChanged";
    public const string CalendarEntryManageDenied = "CalendarEntryManageDenied";
}
