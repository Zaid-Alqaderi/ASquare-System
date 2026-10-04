using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Reports.Application;
using A.Square.InternalSystem.Reports.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Reports.Api;

public static class ReportsModuleExtensions
{
    public static IServiceCollection AddReportsModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapReportsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/reports").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
        group.MapGet("/capabilities", CapabilitiesAsync);
        group.MapGet(string.Empty, ListAsync);
        group.MapPost(string.Empty, CreateAsync);
        group.MapGet("/{reportId:guid}", GetAsync);
        group.MapPatch("/{reportId:guid}", UpdateAsync);
        group.MapPost("/{reportId:guid}/submit", SubmitAsync);
        group.MapPost("/{reportId:guid}/review", ReviewAsync);
        group.MapPost("/{reportId:guid}/attachments", AddAttachmentAsync);
        group.MapGet("/{reportId:guid}/attachments/{attachmentId:guid}/download", DownloadAsync);
        return app;
    }

    private static async Task<IResult> CapabilitiesAsync(IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, IReportsQueryService queries, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct);
        return caller.Failure ?? Results.Ok(await queries.GetCapabilitiesAsync(caller.Context!, ct));
    }

    private static async Task<IResult> ListAsync(HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, IReportsQueryService queries, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        var view = request.Query["view"].ToString(); if (view.Length == 0) view = "mine";
        if (view is not ("mine" or "inbox")) return Results.BadRequest(new { detail = "view must be mine or inbox." });
        var status = request.Query["status"].ToString();
        if (status.Length == 0) status = null;
        if (status is not null && !ReportStatuses.All.Contains(status)) return Results.BadRequest(new { detail = "status is invalid." });
        if (!TryPage(request, out var page, out var pageSize, out var error)) return Results.BadRequest(new { detail = error });
        return Results.Ok(await queries.ListAsync(caller.Context!, new ReportListQuery(view, status, page, pageSize), ct));
    }

    private static async Task<IResult> GetAsync(Guid reportId, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, IReportsQueryService queries, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        return await queries.GetAsync(caller.Context!, reportId, ct) is ReportGetResult.Success success ? Results.Ok(success.Report) : Results.NotFound();
    }

    private static async Task<IResult> CreateAsync(HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, IReportsCommandService commands, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        var json = await ReadJsonAsync(request, ct); if (json.Error is not null) return Results.BadRequest(new { detail = json.Error });
        if (!TryStrings(json.Document!.RootElement, ["title", "body"], true, out var values, out var error)) return Results.BadRequest(new { detail = error });
        var result = await commands.CreateAsync(caller.Context!, new ReportCreateDocument(values["title"]!, values["body"]!), ct);
        return result is ReportMutationResult.Success success ? Results.Created($"/api/v1/reports/{success.Report.Id}", success.Report) : MapMutation(result);
    }

    private static async Task<IResult> UpdateAsync(Guid reportId, HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, IReportsCommandService commands, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        var json = await ReadJsonAsync(request, ct); if (json.Error is not null) return Results.BadRequest(new { detail = json.Error });
        if (!TryStrings(json.Document!.RootElement, ["rowVersion", "title", "body"], true, out var values, out var error) || !TryGuid(values.GetValueOrDefault("rowVersion"), out var version)) return Results.BadRequest(new { detail = error.Length > 0 ? error : "rowVersion must be a non-empty UUID string." });
        return MapMutation(await commands.UpdateAsync(caller.Context!, reportId, new ReportUpdateDocument(version, values["title"]!, values["body"]!), ct));
    }

    private static async Task<IResult> SubmitAsync(Guid reportId, HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, IReportsCommandService commands, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        var json = await ReadJsonAsync(request, ct); if (json.Error is not null) return Results.BadRequest(new { detail = json.Error });
        if (!TryStrings(json.Document!.RootElement, ["rowVersion"], true, out var values, out var error) || !TryGuid(values.GetValueOrDefault("rowVersion"), out var version)) return Results.BadRequest(new { detail = error.Length > 0 ? error : "rowVersion must be a non-empty UUID string." });
        return MapMutation(await commands.SubmitAsync(caller.Context!, reportId, version, ct));
    }

    private static async Task<IResult> ReviewAsync(Guid reportId, HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, IReportsCommandService commands, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        var json = await ReadJsonAsync(request, ct); if (json.Error is not null) return Results.BadRequest(new { detail = json.Error });
        if (!TryStrings(json.Document!.RootElement, ["rowVersion", "decision", "comment"], false, out var values, out var error) || values.GetValueOrDefault("decision") is null || !TryGuid(values.GetValueOrDefault("rowVersion"), out var version)) return Results.BadRequest(new { detail = error.Length > 0 ? error : "rowVersion and decision are required." });
        return MapMutation(await commands.ReviewAsync(caller.Context!, reportId, new ReportReviewDocument(version, values["decision"]!, values.GetValueOrDefault("comment")), ct));
    }

    private static async Task<IResult> AddAttachmentAsync(Guid reportId, HttpRequest request, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, IReportsCommandService commands, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        if (!request.HasFormContentType) return Results.BadRequest(new { detail = "Multipart form content is required." });
        var form = await request.ReadFormAsync(ct);
        if (form.Keys.Any(key => key != "rowVersion") || form.Files.Any(file => file.Name != "file")) return Results.BadRequest(new { detail = "Only file and rowVersion are allowed." });
        if (!TryGuid(form["rowVersion"].ToString(), out var version)) return Results.BadRequest(new { detail = "rowVersion must be a non-empty UUID string." });
        var file = form.Files.GetFile("file"); if (file is null || file.Length == 0) return Results.BadRequest(new { detail = "file is required and must not be empty." });
        await using var stream = file.OpenReadStream();
        return MapMutation(await commands.AddAttachmentAsync(caller.Context!, reportId, new ReportAttachmentUploadDocument(version, file.FileName, file.ContentType, file.Length, stream), ct));
    }

    private static async Task<IResult> DownloadAsync(Guid reportId, Guid attachmentId, IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, IReportsQueryService queries, CancellationToken ct)
    {
        var caller = await ResolveAsync(identities, resolver, ct); if (caller.Failure is not null) return caller.Failure;
        return await queries.DownloadAttachmentAsync(caller.Context!, reportId, attachmentId, ct) switch
        {
            ReportDownloadResult.Success success => new NoStoreResult(Results.Stream(success.Download.Content, success.Download.ContentType, Sanitize(success.Download.FileName), enableRangeProcessing: false)),
            ReportDownloadResult.NotClean => Results.UnprocessableEntity(new { detail = "Attachment is not clean." }),
            ReportDownloadResult.Unavailable => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
            _ => Results.NotFound(),
        };
    }

    private static IResult MapMutation(ReportMutationResult result) => result switch
    {
        ReportMutationResult.Success success => Results.Ok(success.Report),
        ReportMutationResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
        ReportMutationResult.InvalidLifecycle invalid => Results.UnprocessableEntity(new { detail = invalid.Detail }),
        ReportMutationResult.NotFound => Results.NotFound(),
        ReportMutationResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
        ReportMutationResult.Conflict => Results.Conflict(new { detail = "The report was modified by another request." }),
        ReportMutationResult.TooLarge => Results.StatusCode(StatusCodes.Status413PayloadTooLarge),
        ReportMutationResult.NotClean => Results.UnprocessableEntity(new { detail = "The attachment did not pass the safety scan." }),
        ReportMutationResult.Unavailable => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
        _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
    };

    private static async Task<Caller> ResolveAsync(IExternalRequestIdentityAccessor identities, ICurrentEmployeeContextResolver resolver, CancellationToken ct)
    {
        var identity = await identities.ReadAsync(ct); if (!identity.IsAuthenticated) return new(null, Results.Unauthorized());
        var context = await resolver.ResolveAsync(identity, ct); return context is null || context.EmploymentStatus != "Active" ? new(null, Results.StatusCode(403)) : new(context, null);
    }
    private static async Task<JsonRead> ReadJsonAsync(HttpRequest request, CancellationToken ct) { try { return new(await JsonDocument.ParseAsync(request.Body, cancellationToken: ct), null); } catch (JsonException) { return new(null, "Request body must be valid JSON."); } }
    private static bool TryStrings(JsonElement root, string[] allowed, bool allRequired, out Dictionary<string, string?> values, out string error)
    {
        values = []; error = string.Empty; if (root.ValueKind != JsonValueKind.Object) { error = "Request body must be a JSON object."; return false; }
        foreach (var property in root.EnumerateObject())
        {
            if (!allowed.Contains(property.Name, StringComparer.Ordinal)) { error = $"Unknown property '{property.Name}'."; return false; }
            if (property.Value.ValueKind == JsonValueKind.Null) values[property.Name] = null;
            else if (property.Value.ValueKind == JsonValueKind.String) values[property.Name] = property.Value.GetString();
            else { error = $"{property.Name} must be a string or null."; return false; }
        }
        var required = allRequired ? allowed : allowed.Where(name => name is "rowVersion" or "decision");
        foreach (var name in required) if (!values.ContainsKey(name) || values[name] is null) { error = $"{name} is required."; return false; }
        return true;
    }
    private static bool TryGuid(string? value, out Guid parsed) => Guid.TryParse(value, out parsed) && parsed != Guid.Empty;
    private static bool TryPage(HttpRequest request, out int page, out int size, out string error)
    {
        page = 1; size = ReportsRules.DefaultPageSize; error = string.Empty;
        if (request.Query.TryGetValue("page", out var p) && (!int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out page) || page < 1)) { error = "page must be at least 1."; return false; }
        if (request.Query.TryGetValue("pageSize", out var s) && (!int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out size) || size is < 1 or > ReportsRules.MaxPageSize)) { error = "pageSize must be between 1 and 100."; return false; }
        return true;
    }
    private static string Sanitize(string name) => name.Replace("\r", string.Empty).Replace("\n", string.Empty).Replace("\"", "'");
    private sealed record Caller(CurrentEmployeeAuthorizationContext? Context, IResult? Failure);
    private sealed record JsonRead(JsonDocument? Document, string? Error);
    private sealed class NoStoreResult(IResult inner) : IResult { public Task ExecuteAsync(HttpContext context) { context.Response.Headers.CacheControl = "no-store"; return inner.ExecuteAsync(context); } }
}
