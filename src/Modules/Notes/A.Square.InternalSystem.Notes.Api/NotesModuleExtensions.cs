using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Notes.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Notes.Api;

public static class NotesModuleExtensions
{
    public static IServiceCollection AddNotesModule(this IServiceCollection services) => services;
    public static IEndpointRouteBuilder MapNotesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/notes").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
        group.MapGet(string.Empty, ListAsync); group.MapPost(string.Empty, CreateAsync); group.MapGet("/{noteId:guid}", GetAsync);
        group.MapPatch("/{noteId:guid}", UpdateAsync); group.MapPost("/{noteId:guid}/archive", ArchiveAsync); group.MapPost("/{noteId:guid}/restore", RestoreAsync);
        return app;
    }
    private static async Task<IResult> ListAsync(HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, INotesService service, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        var include = false; if (request.Query.TryGetValue("includeArchived", out var raw) && !bool.TryParse(raw, out include)) return Results.BadRequest(new { detail = "includeArchived must be true or false." });
        if (!TryPage(request, out var page, out var size, out var error)) return Results.BadRequest(new { detail = error });
        return Results.Ok(await service.ListAsync(caller.Context!, new PersonalNoteListQuery(include, page, size), ct));
    }
    private static async Task<IResult> GetAsync(Guid noteId, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, INotesService service, CancellationToken ct)
    { var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure; return Map(await service.GetAsync(caller.Context!, noteId, ct)); }
    private static async Task<IResult> CreateAsync(HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, INotesService service, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        var body = await ParseAsync(request, false, ct); if (body.Error is not null) return Results.BadRequest(new { detail = body.Error });
        var result = await service.CreateAsync(caller.Context!, new PersonalNoteCreateDocument(body.Title!, body.Content!), ct);
        return result is PersonalNoteResult.Success success ? Results.Created($"/api/v1/notes/{success.Note.Id}", success.Note) : Map(result);
    }
    private static async Task<IResult> UpdateAsync(Guid noteId, HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, INotesService service, CancellationToken ct)
    { var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure; var body = await ParseAsync(request, true, ct); if (body.Error is not null) return Results.BadRequest(new { detail = body.Error }); return Map(await service.UpdateAsync(caller.Context!, noteId, new PersonalNoteUpdateDocument(body.RowVersion!.Value, body.Title!, body.Content!), ct)); }
    private static Task<IResult> ArchiveAsync(Guid noteId, HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, INotesService service, CancellationToken ct) => LifecycleAsync(noteId, request, identities, resolver, service.ArchiveAsync, ct);
    private static Task<IResult> RestoreAsync(Guid noteId, HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, INotesService service, CancellationToken ct) => LifecycleAsync(noteId, request, identities, resolver, service.RestoreAsync, ct);
    private static async Task<IResult> LifecycleAsync(Guid id, HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, Func<CurrentEmployeeAuthorizationContext, Guid, Guid, CancellationToken, Task<PersonalNoteResult>> action, CancellationToken ct)
    { var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure; var body = await ParseLifecycleAsync(request, ct); if (body.Error is not null) return Results.BadRequest(new { detail = body.Error }); return Map(await action(caller.Context!, id, body.Version, ct)); }
    private static IResult Map(PersonalNoteResult result) => result switch { PersonalNoteResult.Success success => Results.Ok(success.Note), PersonalNoteResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }), PersonalNoteResult.InvalidLifecycle invalid => Results.UnprocessableEntity(new { detail = invalid.Detail }), PersonalNoteResult.Conflict => Results.Conflict(new { detail = "The note was modified by another request." }), _ => Results.NotFound() };
    private static async Task<Caller> ResolveAsync(IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, CancellationToken ct) { var identity = await identities.ReadAsync(ct); if (!identity.IsAuthenticated) return new(null, Results.Unauthorized()); var context = await resolver.ResolveAsync(identity, ct); return context is null || context.EmploymentStatus != "Active" ? new(null, Results.StatusCode(403)) : new(context, null); }
    private static async Task<ParsedBody> ParseAsync(HttpRequest request, bool withVersion, CancellationToken ct)
    {
        try
        {
            using var doc = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct); if (doc.RootElement.ValueKind != JsonValueKind.Object) return new(null, null, null, "Request body must be a JSON object.");
            var allowed = withVersion ? new[] { "rowVersion", "title", "body" } : ["title", "body"];
            string? title = null, body = null, versionRaw = null;
            foreach (var p in doc.RootElement.EnumerateObject()) { if (!allowed.Contains(p.Name) || p.Value.ValueKind != JsonValueKind.String) return new(null, null, null, $"Unknown or invalid property '{p.Name}'."); if (p.Name == "title") title = p.Value.GetString(); else if (p.Name == "body") body = p.Value.GetString(); else versionRaw = p.Value.GetString(); }
            Guid? version = null;
            if (withVersion)
            {
                if (!Guid.TryParse(versionRaw, out var parsed) || parsed == Guid.Empty)
                    return new(null, null, null, "rowVersion must be a non-empty UUID string.");

                version = parsed;
            }
            return title is null || body is null ? new(null, null, null, "title and body are required.") : new(title, body, version, null);
        }
        catch (JsonException) { return new(null, null, null, "Request body must be valid JSON."); }
    }
    private static async Task<(Guid Version, string? Error)> ParseLifecycleAsync(HttpRequest request, CancellationToken ct)
    {
        try
        {
            using var doc = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return (Guid.Empty, "Request body must be a JSON object.");
            string? raw = null;
            foreach (var property in doc.RootElement.EnumerateObject())
            {
                if (property.Name != "rowVersion" || property.Value.ValueKind != JsonValueKind.String)
                    return (Guid.Empty, $"Unknown or invalid property '{property.Name}'.");
                raw = property.Value.GetString();
            }
            return Guid.TryParse(raw, out var version) && version != Guid.Empty
                ? (version, null)
                : (Guid.Empty, "rowVersion must be a non-empty UUID string.");
        }
        catch (JsonException) { return (Guid.Empty, "Request body must be valid JSON."); }
    }
    private static bool TryPage(HttpRequest request, out int page, out int size, out string error) { page = 1; size = NotesRules.DefaultPageSize; error = string.Empty; if (request.Query.TryGetValue("page", out var p) && (!int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out page) || page < 1)) { error = "page must be at least 1."; return false; } if (request.Query.TryGetValue("pageSize", out var s) && (!int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out size) || size is < 1 or > NotesRules.MaxPageSize)) { error = "pageSize must be between 1 and 100."; return false; } return true; }
    private sealed record Caller(CurrentEmployeeAuthorizationContext? Context, IResult? Failure);
    private sealed record ParsedBody(string? Title, string? Content, Guid? RowVersion, string? Error);
}
