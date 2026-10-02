using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Notes.Application;

public sealed record PersonalNoteDto(Guid Id, string Title, string Body, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset? ArchivedAt, bool IsArchived, Guid RowVersion);
public sealed record PersonalNoteListResult(IReadOnlyList<PersonalNoteDto> Items, int Page, int PageSize, int TotalCount);
public sealed record PersonalNoteListQuery(bool IncludeArchived, int Page, int PageSize);
public sealed record PersonalNoteCreateDocument(string Title, string Body);
public sealed record PersonalNoteUpdateDocument(Guid RowVersion, string Title, string Body);

public abstract record PersonalNoteResult
{
    public sealed record Success(PersonalNoteDto Note) : PersonalNoteResult;
    public sealed record ValidationFailed(string Detail) : PersonalNoteResult;
    public sealed record InvalidLifecycle(string Detail) : PersonalNoteResult;
    public sealed record NotFound : PersonalNoteResult;
    public sealed record Conflict : PersonalNoteResult;
}

public interface INotesService
{
    Task<PersonalNoteListResult> ListAsync(CurrentEmployeeAuthorizationContext caller, PersonalNoteListQuery query, CancellationToken cancellationToken = default);
    Task<PersonalNoteResult> GetAsync(CurrentEmployeeAuthorizationContext caller, Guid noteId, CancellationToken cancellationToken = default);
    Task<PersonalNoteResult> CreateAsync(CurrentEmployeeAuthorizationContext caller, PersonalNoteCreateDocument document, CancellationToken cancellationToken = default);
    Task<PersonalNoteResult> UpdateAsync(CurrentEmployeeAuthorizationContext caller, Guid noteId, PersonalNoteUpdateDocument document, CancellationToken cancellationToken = default);
    Task<PersonalNoteResult> ArchiveAsync(CurrentEmployeeAuthorizationContext caller, Guid noteId, Guid rowVersion, CancellationToken cancellationToken = default);
    Task<PersonalNoteResult> RestoreAsync(CurrentEmployeeAuthorizationContext caller, Guid noteId, Guid rowVersion, CancellationToken cancellationToken = default);
}

public static class NotesRules
{
    public const int TitleMax = 255;
    public const int BodyMax = 20_000;
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public static string? CanonicalTrimToNull(string? value) => value?.Trim(' ', '\t', '\n', '\r') is { Length: > 0 } normalized ? normalized : null;
    public static bool TryNormalize(string? title, string? body, out string normalizedTitle, out string normalizedBody, out string error)
    {
        normalizedTitle = CanonicalTrimToNull(title) ?? string.Empty;
        normalizedBody = CanonicalTrimToNull(body) ?? string.Empty;
        if (normalizedTitle.Length == 0 || normalizedTitle.EnumerateRunes().Count() > TitleMax)
        {
            error = "Title must contain between 1 and 255 Unicode characters.";
            return false;
        }
        if (normalizedBody.Length == 0 || normalizedBody.EnumerateRunes().Count() > BodyMax)
        {
            error = "Body must contain between 1 and 20000 Unicode characters.";
            return false;
        }
        error = string.Empty;
        return true;
    }
}
