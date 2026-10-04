using A.Square.InternalSystem.Calendar.Application;

namespace A.Square.InternalSystem.MeetingDetails.Application;

public sealed record MeetingDetailsParentHttpDto(
    string Title,
    string EntryType,
    string Status,
    bool IsAllDay,
    DateOnly? StartDate,
    DateOnly? EndDate,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string? TimeZoneId);

public sealed record MeetingNoteDto(
    Guid Id,
    string Content,
    Guid AuthorEmployeeId,
    DateTimeOffset CreatedAt);

public sealed record MeetingDiscussionPointDto(
    Guid Id,
    string Content,
    Guid AuthorEmployeeId,
    DateTimeOffset CreatedAt);

public sealed record MeetingDecisionDto(
    Guid Id,
    string Content,
    Guid AuthorEmployeeId,
    DateTimeOffset CreatedAt);

public sealed record MeetingActionItemDto(
    Guid Id,
    string Description,
    Guid? OwnerEmployeeId,
    DateOnly? DueDate,
    Guid AuthorEmployeeId,
    DateTimeOffset CreatedAt);

public sealed record MeetingDetailsResponseDto(
    Guid CalendarEntryId,
    Guid Id,
    IReadOnlyList<MeetingNoteDto> Notes,
    IReadOnlyList<MeetingDiscussionPointDto> DiscussionPoints,
    IReadOnlyList<MeetingDecisionDto> Decisions,
    IReadOnlyList<MeetingActionItemDto> ActionItems,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    MeetingDetailsParentHttpDto Parent);

public static class MeetingDetailsParentMapper
{
    public static MeetingDetailsParentHttpDto ToHttpParent(CalendarMeetingDetailsParentDto parent) =>
        new(
            parent.Title,
            parent.EntryType,
            parent.Status,
            parent.IsAllDay,
            parent.StartDate,
            parent.EndDate,
            parent.StartsAt,
            parent.EndsAt,
            parent.TimeZoneId);
}

public sealed record MeetingDetailsAddNoteDocument(string Content);

public sealed record MeetingDetailsAddDiscussionPointDocument(string Content);

public sealed record MeetingDetailsAddDecisionDocument(string Content);

public sealed record MeetingDetailsAddActionItemDocument(
    string Description,
    Guid? OwnerEmployeeId,
    DateOnly? DueDate);

public abstract record MeetingDetailsGetResult
{
    public sealed record Success(MeetingDetailsResponseDto Details) : MeetingDetailsGetResult;

    public sealed record NotFound : MeetingDetailsGetResult;

    public sealed record Conflict(string Detail) : MeetingDetailsGetResult;
}

public abstract record MeetingDetailsAddResult
{
    public sealed record Success(MeetingDetailsResponseDto Details) : MeetingDetailsAddResult;

    public sealed record ValidationFailed(string Detail) : MeetingDetailsAddResult;

    public sealed record NotFound : MeetingDetailsAddResult;
}

public interface IMeetingDetailsQueryService
{
    Task<MeetingDetailsGetResult> GetAsync(
        Guid calendarEntryId,
        CancellationToken cancellationToken = default);
}

public interface IMeetingDetailsCommandService
{
    Task<MeetingDetailsMutationGateResult> BeginMutationAsync(
        Guid actorEmployeeId,
        Guid calendarEntryId,
        CancellationToken cancellationToken = default);

    Task AbortMutationAsync(CancellationToken cancellationToken = default);

    Task<MeetingDetailsAddResult> AddNoteAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsAddNoteDocument document,
        CancellationToken cancellationToken = default);

    Task<MeetingDetailsAddResult> AddDiscussionPointAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsAddDiscussionPointDocument document,
        CancellationToken cancellationToken = default);

    Task<MeetingDetailsAddResult> AddDecisionAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsAddDecisionDocument document,
        CancellationToken cancellationToken = default);

    Task<MeetingDetailsAddResult> AddActionItemAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsAddActionItemDocument document,
        CancellationToken cancellationToken = default);

    Task RecordManageDeniedAsync(
        Guid actorEmployeeId,
        Guid calendarEntryId,
        CancellationToken cancellationToken = default);
}

public abstract record MeetingDetailsMutationGateResult
{
    public sealed record Proceed(CalendarMeetingDetailsParentDto Parent) : MeetingDetailsMutationGateResult;

    public sealed record NotFound : MeetingDetailsMutationGateResult;

    public sealed record Ineligible : MeetingDetailsMutationGateResult;

    public sealed record Denied : MeetingDetailsMutationGateResult;

    public sealed record NotScheduled : MeetingDetailsMutationGateResult;
}
