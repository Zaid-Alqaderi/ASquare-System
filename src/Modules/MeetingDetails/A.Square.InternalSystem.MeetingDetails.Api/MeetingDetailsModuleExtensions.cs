using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.MeetingDetails.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.MeetingDetails.Api;

public static class MeetingDetailsModuleExtensions
{
    public static IServiceCollection AddMeetingDetailsModule(this IServiceCollection services) =>
        services.AddMeetingDetailsInfrastructure();

    public static IEndpointRouteBuilder MapMeetingDetailsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/calendar/{calendarEntryId:guid}/details").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
        group.MapGet(string.Empty, GetAsync);
        group.MapPost("/notes", AddNoteAsync);
        group.MapPost("/discussion-points", AddDiscussionPointAsync);
        group.MapPost("/decisions", AddDecisionAsync);
        group.MapPost("/action-items", AddActionItemAsync);
        return app;
    }

    private static async Task<IResult> GetAsync(
        Guid calendarEntryId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IMeetingDetailsQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetAsync(calendarEntryId, cancellationToken);
        return result switch
        {
            MeetingDetailsGetResult.Success success => Results.Ok(success.Details),
            MeetingDetailsGetResult.NotFound => Results.NotFound(),
            MeetingDetailsGetResult.Conflict conflict => Results.Conflict(new { detail = conflict.Detail }),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static Task<IResult> AddNoteAsync(
        Guid calendarEntryId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IMeetingDetailsCommandService commands,
        CancellationToken cancellationToken) =>
        AddAsync<MeetingDetailsAddNoteDocument>(
            calendarEntryId,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            MeetingDetailsAddJsonParsers.TryParseNote,
            commands.AddNoteAfterGateAsync,
            cancellationToken);

    private static Task<IResult> AddDiscussionPointAsync(
        Guid calendarEntryId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IMeetingDetailsCommandService commands,
        CancellationToken cancellationToken) =>
        AddAsync<MeetingDetailsAddDiscussionPointDocument>(
            calendarEntryId,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            MeetingDetailsAddJsonParsers.TryParseDiscussionPoint,
            commands.AddDiscussionPointAfterGateAsync,
            cancellationToken);

    private static Task<IResult> AddDecisionAsync(
        Guid calendarEntryId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IMeetingDetailsCommandService commands,
        CancellationToken cancellationToken) =>
        AddAsync<MeetingDetailsAddDecisionDocument>(
            calendarEntryId,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            MeetingDetailsAddJsonParsers.TryParseDecision,
            commands.AddDecisionAfterGateAsync,
            cancellationToken);

    private static Task<IResult> AddActionItemAsync(
        Guid calendarEntryId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IMeetingDetailsCommandService commands,
        CancellationToken cancellationToken) =>
        AddAsync<MeetingDetailsAddActionItemDocument>(
            calendarEntryId,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            MeetingDetailsAddJsonParsers.TryParseActionItem,
            commands.AddActionItemAfterGateAsync,
            cancellationToken);

    private delegate bool TryParseDocument<TDocument>(JsonElement root, out TDocument? document, out string error);

    private static async Task<IResult> AddAsync<TDocument>(
        Guid calendarEntryId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IMeetingDetailsCommandService commands,
        TryParseDocument<TDocument> tryParse,
        Func<Guid, Calendar.Application.CalendarMeetingDetailsParentDto, TDocument, CancellationToken, Task<MeetingDetailsAddResult>> addAfterGate,
        CancellationToken cancellationToken)
        where TDocument : class
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var gate = await commands.BeginMutationAsync(caller.Context!.EmployeeId, calendarEntryId, cancellationToken);
        switch (gate)
        {
            case MeetingDetailsMutationGateResult.NotFound:
                return Results.NotFound();
            case MeetingDetailsMutationGateResult.Ineligible:
                return Results.Conflict(new { detail = MeetingDetailsAggregateValidation.ParentIneligibleDetail });
            case MeetingDetailsMutationGateResult.Denied:
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            case MeetingDetailsMutationGateResult.NotScheduled:
                return Results.Conflict(new { detail = "Parent calendar entry must be Scheduled to add meeting details." });
            case MeetingDetailsMutationGateResult.Proceed proceed:
                var jsonRead = await TryReadJsonDocumentAsync(request, cancellationToken);
                if (jsonRead.FailureDetail is not null)
                {
                    await commands.AbortMutationAsync(cancellationToken);
                    return Results.BadRequest(new { detail = jsonRead.FailureDetail });
                }

                var json = jsonRead.Document
                    ?? throw new InvalidOperationException("Meeting Details add JSON document was expected.");
                using (json)
                {
                    if (!tryParse(json.RootElement, out var document, out var parseError))
                    {
                        await commands.AbortMutationAsync(cancellationToken);
                        return Results.BadRequest(new { detail = parseError });
                    }

                    var result = await addAfterGate(caller.Context!.EmployeeId, proceed.Parent, document!, cancellationToken);
                    return result switch
                    {
                        MeetingDetailsAddResult.Success success => Results.Created(
                            $"/api/v1/calendar/{calendarEntryId}/details",
                            success.Details),
                        MeetingDetailsAddResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
                        MeetingDetailsAddResult.NotFound => Results.NotFound(),
                        _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
                    };
                }

            default:
                return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }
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

    private static async Task<JsonReadResult> TryReadJsonDocumentAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
            return new JsonReadResult(document, null);
        }
        catch (JsonException)
        {
            return new JsonReadResult(null, "Request body must be valid JSON.");
        }
    }

    private sealed record CallerResolution(CurrentEmployeeAuthorizationContext? Context, IResult? Failure);

    private sealed record JsonReadResult(JsonDocument? Document, string? FailureDetail);
}
