using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Notes.Application;
using A.Square.InternalSystem.Notes.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseNotesService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : INotesService
{
    public async Task<PersonalNoteListResult> ListAsync(CurrentEmployeeAuthorizationContext caller, PersonalNoteListQuery query, CancellationToken cancellationToken = default)
    {
        var notes = database.PersonalNotes.AsNoTracking().Where(note => note.OwnerEmployeeId == caller.EmployeeId);
        if (!query.IncludeArchived) notes = notes.Where(note => note.ArchivedAt == null);
        var count = await notes.CountAsync(cancellationToken);
        var items = await notes.OrderByDescending(note => note.UpdatedAt).ThenBy(note => note.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(note => Map(note)).ToListAsync(cancellationToken);
        return new PersonalNoteListResult(items, query.Page, query.PageSize, count);
    }

    public async Task<PersonalNoteResult> GetAsync(CurrentEmployeeAuthorizationContext caller, Guid noteId, CancellationToken cancellationToken = default)
    {
        var note = await database.PersonalNotes.AsNoTracking().SingleOrDefaultAsync(item => item.Id == noteId && item.OwnerEmployeeId == caller.EmployeeId, cancellationToken);
        return note is null ? new PersonalNoteResult.NotFound() : new PersonalNoteResult.Success(Map(note));
    }

    public async Task<PersonalNoteResult> CreateAsync(CurrentEmployeeAuthorizationContext caller, PersonalNoteCreateDocument document, CancellationToken cancellationToken = default)
    {
        if (!NotesRules.TryNormalize(document.Title, document.Body, out var title, out var body, out var error)) return new PersonalNoteResult.ValidationFailed(error);
        var now = timeProvider.GetUtcNow();
        var note = new PersonalNote(Guid.NewGuid(), caller.EmployeeId, title, body, now, Guid.NewGuid());
        database.PersonalNotes.Add(note);
        await AuditAsync(caller.EmployeeId, note.Id, "NoteCreated", now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        return new PersonalNoteResult.Success(Map(note));
    }

    public async Task<PersonalNoteResult> UpdateAsync(CurrentEmployeeAuthorizationContext caller, Guid noteId, PersonalNoteUpdateDocument document, CancellationToken cancellationToken = default)
    {
        var note = await LoadAsync(caller.EmployeeId, noteId, cancellationToken);
        if (note is null) return new PersonalNoteResult.NotFound();
        if (note.RowVersion != document.RowVersion) return new PersonalNoteResult.Conflict();
        if (note.IsArchived) return new PersonalNoteResult.InvalidLifecycle("An archived note must be restored before editing.");
        if (!NotesRules.TryNormalize(document.Title, document.Body, out var title, out var body, out var error)) return new PersonalNoteResult.ValidationFailed(error);
        if (note.Title == title && note.Body == body) return new PersonalNoteResult.Success(Map(note));
        var now = timeProvider.GetUtcNow();
        note.Edit(title, body, now);
        await AuditAsync(caller.EmployeeId, note.Id, "NoteUpdated", now, cancellationToken);
        return await SaveAsync(note, cancellationToken);
    }

    public Task<PersonalNoteResult> ArchiveAsync(CurrentEmployeeAuthorizationContext caller, Guid noteId, Guid rowVersion, CancellationToken cancellationToken = default) =>
        LifecycleAsync(caller, noteId, rowVersion, true, cancellationToken);

    public Task<PersonalNoteResult> RestoreAsync(CurrentEmployeeAuthorizationContext caller, Guid noteId, Guid rowVersion, CancellationToken cancellationToken = default) =>
        LifecycleAsync(caller, noteId, rowVersion, false, cancellationToken);

    private async Task<PersonalNoteResult> LifecycleAsync(CurrentEmployeeAuthorizationContext caller, Guid noteId, Guid rowVersion, bool archive, CancellationToken cancellationToken)
    {
        var note = await LoadAsync(caller.EmployeeId, noteId, cancellationToken);
        if (note is null) return new PersonalNoteResult.NotFound();
        if (note.RowVersion != rowVersion) return new PersonalNoteResult.Conflict();
        var now = timeProvider.GetUtcNow();
        var changed = archive ? note.Archive(now) : note.Restore(now);
        if (!changed) return new PersonalNoteResult.Success(Map(note));
        await AuditAsync(caller.EmployeeId, note.Id, archive ? "NoteArchived" : "NoteRestored", now, cancellationToken);
        return await SaveAsync(note, cancellationToken);
    }

    private Task<PersonalNote?> LoadAsync(Guid ownerId, Guid noteId, CancellationToken cancellationToken) =>
        database.PersonalNotes.SingleOrDefaultAsync(note => note.Id == noteId && note.OwnerEmployeeId == ownerId, cancellationToken);

    private async Task<PersonalNoteResult> SaveAsync(PersonalNote note, CancellationToken cancellationToken)
    {
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { database.ChangeTracker.Clear(); return new PersonalNoteResult.Conflict(); }
        return new PersonalNoteResult.Success(Map(note));
    }

    private Task AuditAsync(Guid actorId, Guid noteId, string action, DateTimeOffset now, CancellationToken cancellationToken) =>
        auditWriter.AppendAsync(new SharedAuditEventAppendRequest(Guid.NewGuid(), actorId, NotesAuditCodes.ModuleCode, action, NotesAuditCodes.ResourceType, noteId, SharedAuditOutcomes.Succeeded, null, null, null, now), cancellationToken);

    private static PersonalNoteDto Map(PersonalNote note) => new(note.Id, note.Title, note.Body, note.CreatedAt, note.UpdatedAt, note.ArchivedAt, note.IsArchived, note.RowVersion);
}
