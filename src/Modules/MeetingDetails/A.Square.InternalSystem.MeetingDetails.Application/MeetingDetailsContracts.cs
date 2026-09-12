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

public sealed record MeetingDiscussionPointDto(
    Guid Id,
    string Content,
    int DisplayOrder);

public sealed record MeetingDecisionDto(
    Guid Id,
    string Content,
    int DisplayOrder);

public sealed record MeetingActionItemDto(
    Guid Id,
    string Description,
    Guid? OwnerEmployeeId,
    DateOnly? DueDate,
    int DisplayOrder);

public sealed record MeetingDetailsResponseDto(
    Guid CalendarEntryId,
    Guid Id,
    string? Summary,
    string? AdditionalNotes,
    IReadOnlyList<MeetingDiscussionPointDto> DiscussionPoints,
    IReadOnlyList<MeetingDecisionDto> Decisions,
    IReadOnlyList<MeetingActionItemDto> ActionItems,
    Guid RecordedByEmployeeId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    Guid RowVersion,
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

public sealed record MeetingDetailsDiscussionPointInput(string Content);

public sealed record MeetingDetailsDecisionInput(string Content);

public sealed record MeetingDetailsActionItemInput(
    string Description,
    Guid? OwnerEmployeeId,
    DateOnly? DueDate);

public sealed record MeetingDetailsCreateDocument(
    string? Summary,
    string? AdditionalNotes,
    IReadOnlyList<MeetingDetailsDiscussionPointInput>? DiscussionPoints,
    IReadOnlyList<MeetingDetailsDecisionInput>? Decisions,
    IReadOnlyList<MeetingDetailsActionItemInput>? ActionItems);

public sealed record MeetingDetailsPatchDocument(
    Guid RowVersion,
    bool SummarySpecified,
    string? Summary,
    bool AdditionalNotesSpecified,
    string? AdditionalNotes,
    bool DiscussionPointsSpecified,
    IReadOnlyList<MeetingDetailsDiscussionPointInput>? DiscussionPoints,
    bool DecisionsSpecified,
    IReadOnlyList<MeetingDetailsDecisionInput>? Decisions,
    bool ActionItemsSpecified,
    IReadOnlyList<MeetingDetailsActionItemInput>? ActionItems);

public abstract record MeetingDetailsGetResult
{
    public sealed record Success(MeetingDetailsResponseDto Details) : MeetingDetailsGetResult;

    public sealed record NotFound : MeetingDetailsGetResult;

    public sealed record Conflict(string Detail) : MeetingDetailsGetResult;
}

public abstract record MeetingDetailsCreateResult
{
    public sealed record Success(MeetingDetailsResponseDto Details) : MeetingDetailsCreateResult;

    public sealed record ValidationFailed(string Detail) : MeetingDetailsCreateResult;

    public sealed record NotFound : MeetingDetailsCreateResult;

    public sealed record Denied : MeetingDetailsCreateResult;

    public sealed record Conflict(string Detail) : MeetingDetailsCreateResult;
}

public abstract record MeetingDetailsUpdateResult
{
    public sealed record Success(MeetingDetailsResponseDto Details) : MeetingDetailsUpdateResult;

    public sealed record NoOp(MeetingDetailsResponseDto Details) : MeetingDetailsUpdateResult;

    public sealed record ValidationFailed(string Detail) : MeetingDetailsUpdateResult;

    public sealed record NotFound : MeetingDetailsUpdateResult;

    public sealed record Denied : MeetingDetailsUpdateResult;

    public sealed record ConcurrencyConflict : MeetingDetailsUpdateResult;

    public sealed record Conflict(string Detail) : MeetingDetailsUpdateResult;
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

    Task<MeetingDetailsCreateResult> CreateAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsCreateDocument document,
        CancellationToken cancellationToken = default);

    Task<MeetingDetailsUpdateResult> UpdateAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsPatchDocument document,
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
