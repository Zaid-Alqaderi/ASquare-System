using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Calendar.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Calendar.Api;

public static class CalendarModuleExtensions
{
    public static IServiceCollection AddCalendarModule(this IServiceCollection services) =>
        services.AddCalendarInfrastructure();

    public static IEndpointRouteBuilder MapCalendarEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/calendar").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);

        group.MapGet(string.Empty, ListAsync);
        group.MapGet("/{id:guid}", GetByIdAsync);
        group.MapPost(string.Empty, CreateAsync);
        group.MapPatch("/{id:guid}", PatchAsync);
        group.MapPost("/{id:guid}/cancel", CancelAsync);
        group.MapPost("/{id:guid}/archive", ArchiveAsync);
        group.MapPost("/{id:guid}/restore", RestoreAsync);
        group.MapPut("/{id:guid}/participants", PutParticipantsAsync);

        return app;
    }

    private static async Task<IResult> ListAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ICalendarQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!TryParseListQuery(request, out var listQuery, out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await queries.ListAsync(listQuery, cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ICalendarQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var detail = await queries.GetVisibleAsync(id, cancellationToken);
        return detail is null ? Results.NotFound() : Results.Ok(detail);
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ICalendarCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var parsed = await ReadJsonAsync(request, cancellationToken);
        if (parsed.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = parsed.FailureDetail });
        }

        if (!CalendarCreateJsonParser.TryParse(parsed.Document!.RootElement, out var createDocument, out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        if (!CalendarAuthorization.CanCreate(
                caller.Context!,
                createDocument!.EntryType,
                createDocument.ProjectScope,
                createDocument.EntryType == CalendarEntryTypes.EventDate
                    ? CalendarKnownIds.EventsDepartmentId
                    : createDocument.DepartmentId))
        {
            await commands.RecordCreateDeniedAsync(caller.Context!.EmployeeId, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var result = await commands.CreateAsync(caller.Context!.EmployeeId, createDocument, cancellationToken);
        return result switch
        {
            CalendarCreateResult.Success success => Results.Created(
                $"/api/v1/calendar/{success.Entry.Id}",
                success.Entry),
            CalendarCreateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            CalendarCreateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> PatchAsync(
        Guid id,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ICalendarQueryService queries,
        ICalendarCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var visible = await queries.GetVisibleAsync(id, cancellationToken);
        if (visible is null)
        {
            return Results.NotFound();
        }

        if (!CalendarAuthorization.CanManage(
                caller.Context!,
                visible.EntryType,
                visible.ProjectScope,
                visible.Department?.Id,
                visible.CreatedBy.EmployeeId))
        {
            await commands.RecordManageDeniedAsync(caller.Context!.EmployeeId, id, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var parsed = await ReadJsonAsync(request, cancellationToken);
        if (parsed.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = parsed.FailureDetail });
        }

        if (!CalendarPatchJsonParser.TryParse(
                parsed.Document!.RootElement,
                visible.EntryType,
                out var patchDocument,
                out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.UpdateAsync(caller.Context!.EmployeeId, id, patchDocument!, cancellationToken);
        return MapUpdateResult(result);
    }

    private static Task<IResult> CancelAsync(
        Guid id,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ICalendarQueryService queries,
        ICalendarCommandService commands,
        CancellationToken cancellationToken) =>
        LifecycleAsync(id, request, identityAccessor, employeeResolver, queries, commands, commands.CancelAsync, cancellationToken);

    private static Task<IResult> ArchiveAsync(
        Guid id,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ICalendarQueryService queries,
        ICalendarCommandService commands,
        CancellationToken cancellationToken) =>
        LifecycleAsync(id, request, identityAccessor, employeeResolver, queries, commands, commands.ArchiveAsync, cancellationToken);

    private static Task<IResult> RestoreAsync(
        Guid id,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ICalendarQueryService queries,
        ICalendarCommandService commands,
        CancellationToken cancellationToken) =>
        LifecycleAsync(id, request, identityAccessor, employeeResolver, queries, commands, commands.RestoreAsync, cancellationToken);

    private static async Task<IResult> LifecycleAsync(
        Guid id,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ICalendarQueryService queries,
        ICalendarCommandService commands,
        Func<Guid, Guid, Guid, CancellationToken, Task<CalendarLifecycleResult>> action,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var visible = await queries.GetVisibleAsync(id, cancellationToken);
        if (visible is null)
        {
            return Results.NotFound();
        }

        if (!CalendarAuthorization.CanManage(
                caller.Context!,
                visible.EntryType,
                visible.ProjectScope,
                visible.Department?.Id,
                visible.CreatedBy.EmployeeId))
        {
            await commands.RecordManageDeniedAsync(caller.Context!.EmployeeId, id, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var parsed = await ReadJsonAsync(request, cancellationToken);
        if (parsed.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = parsed.FailureDetail });
        }

        if (!CalendarLifecycleJsonParser.TryParseRowVersion(
                parsed.Document!.RootElement,
                out var rowVersion,
                out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await action(caller.Context!.EmployeeId, id, rowVersion, cancellationToken);
        return MapLifecycleResult(result);
    }

    private static async Task<IResult> PutParticipantsAsync(
        Guid id,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ICalendarQueryService queries,
        ICalendarCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var visible = await queries.GetVisibleAsync(id, cancellationToken);
        if (visible is null)
        {
            return Results.NotFound();
        }

        if (!CalendarAuthorization.CanManage(
                caller.Context!,
                visible.EntryType,
                visible.ProjectScope,
                visible.Department?.Id,
                visible.CreatedBy.EmployeeId))
        {
            await commands.RecordManageDeniedAsync(caller.Context!.EmployeeId, id, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var parsed = await ReadJsonAsync(request, cancellationToken);
        if (parsed.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = parsed.FailureDetail });
        }

        if (!CalendarParticipantsPutJsonParser.TryParse(
                parsed.Document!.RootElement,
                out var putDocument,
                out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.ReplaceParticipantsAsync(
            caller.Context!.EmployeeId,
            id,
            putDocument!,
            cancellationToken);
        return result switch
        {
            CalendarParticipantsPutResult.Success success => Results.Ok(success.Entry),
            CalendarParticipantsPutResult.NoOp noOp => Results.Ok(noOp.Entry),
            CalendarParticipantsPutResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            CalendarParticipantsPutResult.NotFound => Results.NotFound(),
            CalendarParticipantsPutResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The calendar entry was modified by another request." }),
            CalendarParticipantsPutResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            CalendarParticipantsPutResult.Conflict conflict => Results.Conflict(new { detail = conflict.Detail }),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static bool TryParseListQuery(HttpRequest request, out CalendarListQuery query, out string error)
    {
        query = null!;
        error = string.Empty;

        if (!TryReadSingle(request, "filter", out var filterRaw, out error) ||
            !TryReadSingle(request, "status", out var statusRaw, out error) ||
            !TryReadSingle(request, "timePhase", out var timePhaseRaw, out error) ||
            !TryReadSingle(request, "from", out var fromRaw, out error) ||
            !TryReadSingle(request, "to", out var toRaw, out error) ||
            !TryReadSingle(request, "departmentId", out var departmentRaw, out error) ||
            !TryReadSingle(request, "page", out var pageRaw, out error) ||
            !TryReadSingle(request, "pageSize", out var pageSizeRaw, out error) ||
            !TryReadSingle(request, "search", out var searchRaw, out error))
        {
            return false;
        }

        var filter = filterRaw ?? CalendarListFilters.All;
        if (!CalendarListFilters.AllValues.Contains(filter))
        {
            error = "filter is invalid.";
            return false;
        }

        var status = statusRaw ?? CalendarStatusFilters.Scheduled;
        if (!CalendarStatusFilters.AllValues.Contains(status))
        {
            error = "status is invalid.";
            return false;
        }

        string? timePhase = null;
        if (timePhaseRaw is not null)
        {
            if (!CalendarTimePhases.AllValues.Contains(timePhaseRaw))
            {
                error = "timePhase is invalid.";
                return false;
            }

            timePhase = timePhaseRaw;
        }

        DateOnly? from = null;
        if (fromRaw is not null)
        {
            if (!DateOnly.TryParseExact(
                    fromRaw,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsedFrom))
            {
                error = "from must be an ISO date string (yyyy-MM-dd).";
                return false;
            }

            from = parsedFrom;
        }

        DateOnly? to = null;
        if (toRaw is not null)
        {
            if (!DateOnly.TryParseExact(
                    toRaw,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsedTo))
            {
                error = "to must be an ISO date string (yyyy-MM-dd).";
                return false;
            }

            if (!CalendarListQueryConstraints.TryGetExclusiveUpperBound(parsedTo, out _, out error))
            {
                return false;
            }

            to = parsedTo;
        }

        if (from is DateOnly fromDate && to is DateOnly toDate && fromDate > toDate)
        {
            error = "from must not be after to.";
            return false;
        }

        Guid? departmentId = null;
        if (departmentRaw is not null)
        {
            if (departmentRaw.Length == 0 ||
                !Guid.TryParse(departmentRaw, out var parsedDepartment) ||
                parsedDepartment == Guid.Empty)
            {
                error = "departmentId must be a nonempty UUID.";
                return false;
            }

            departmentId = parsedDepartment;
        }

        if (!TryParsePositiveInt(pageRaw, defaultValue: 1, min: 1, max: null, "page", out var page, out error) ||
            !TryParsePositiveInt(pageSizeRaw, defaultValue: 25, min: 1, max: 100, "pageSize", out var pageSize, out error))
        {
            return false;
        }

        if (!CalendarListQueryConstraints.TryGetSkipOffset(page, pageSize, out _, out error))
        {
            return false;
        }

        var search = CalendarFieldNormalization.CanonicalTrimToNull(searchRaw);
        if (search is not null &&
            CalendarFieldNormalization.UnicodeScalarCount(search) > CalendarFieldNormalization.SearchMaxScalars)
        {
            error = "search must not exceed 100 Unicode scalar values.";
            return false;
        }

        query = new CalendarListQuery(filter, status, timePhase, from, to, departmentId, page, pageSize, search);
        return true;
    }

    private static bool TryReadSingle(HttpRequest request, string name, out string? value, out string error)
    {
        value = null;
        error = string.Empty;
        if (!request.Query.TryGetValue(name, out var values))
        {
            return true;
        }

        if (values.Count > 1)
        {
            error = $"Query parameter '{name}' must not be repeated.";
            return false;
        }

        value = values[0];
        return true;
    }

    private static bool TryParsePositiveInt(
        string? raw,
        int defaultValue,
        int min,
        int? max,
        string name,
        out int value,
        out string error)
    {
        value = defaultValue;
        error = string.Empty;
        if (raw is null)
        {
            return true;
        }

        if (raw.Length == 0 ||
            raw.Any(character => character is ' ' or '\t') ||
            raw.Contains('.', StringComparison.Ordinal) ||
            raw.StartsWith('+') ||
            raw.StartsWith('-') ||
            !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out value))
        {
            error = $"{name} must be a base-10 integer.";
            return false;
        }

        if (value < min || (max is int maxValue && value > maxValue))
        {
            error = max is null
                ? $"{name} must be >= {min}."
                : $"{name} must be between {min} and {max}.";
            return false;
        }

        return true;
    }

    private static async Task<CallerResolution> ResolveActiveCallerAsync(
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        CancellationToken cancellationToken)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        if (!identity.IsAuthenticated)
        {
            return new CallerResolution(null, Results.Unauthorized());
        }

        var context = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (context is null ||
            !string.Equals(context.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return new CallerResolution(null, Results.StatusCode(StatusCodes.Status403Forbidden));
        }

        return new CallerResolution(context, null);
    }

    private static async Task<JsonReadResult> ReadJsonAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return new JsonReadResult(null, "Request body must be valid JSON.");
        }

        return new JsonReadResult(document, null);
    }

    private static IResult MapUpdateResult(CalendarUpdateResult result) =>
        result switch
        {
            CalendarUpdateResult.Success success => Results.Ok(success.Entry),
            CalendarUpdateResult.NoOp noOp => Results.Ok(noOp.Entry),
            CalendarUpdateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            CalendarUpdateResult.NotFound => Results.NotFound(),
            CalendarUpdateResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The calendar entry was modified by another request." }),
            CalendarUpdateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            CalendarUpdateResult.Conflict conflict => Results.Conflict(new { detail = conflict.Detail }),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private static IResult MapLifecycleResult(CalendarLifecycleResult result) =>
        result switch
        {
            CalendarLifecycleResult.Success success => Results.Ok(success.Entry),
            CalendarLifecycleResult.NoOp noOp => Results.Ok(noOp.Entry),
            CalendarLifecycleResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            CalendarLifecycleResult.NotFound => Results.NotFound(),
            CalendarLifecycleResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The calendar entry was modified by another request." }),
            CalendarLifecycleResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            CalendarLifecycleResult.Conflict conflict => Results.Conflict(new { detail = conflict.Detail }),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private sealed record CallerResolution(CurrentEmployeeAuthorizationContext? Context, IResult? Failure);

    private sealed record JsonReadResult(JsonDocument? Document, string? FailureDetail);
}
