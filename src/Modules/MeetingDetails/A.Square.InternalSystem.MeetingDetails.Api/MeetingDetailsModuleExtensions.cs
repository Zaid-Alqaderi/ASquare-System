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
        group.MapPost(string.Empty, CreateAsync);
        group.MapPatch(string.Empty, PatchAsync);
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

    private static async Task<IResult> CreateAsync(
        Guid calendarEntryId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IMeetingDetailsCommandService commands,
        CancellationToken cancellationToken)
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
                return Results.Conflict(new { detail = "Parent calendar entry must be Scheduled to create meeting details." });
            case MeetingDetailsMutationGateResult.Proceed proceed:
                break;
            default:
                return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }

        var jsonRead = await TryReadJsonDocumentAsync(request, cancellationToken);
        if (jsonRead.FailureDetail is not null)
        {
            await commands.AbortMutationAsync(cancellationToken);
            return Results.BadRequest(new { detail = jsonRead.FailureDetail });
        }

        var createJson = jsonRead.Document
            ?? throw new InvalidOperationException("Meeting Details create JSON document was expected.");
        using (createJson)
        {
            if (!MeetingDetailsCreateJsonParser.TryParse(
                    createJson.RootElement,
                    out var createDocument,
                    out var parseError))
            {
                await commands.AbortMutationAsync(cancellationToken);
                return Results.BadRequest(new { detail = parseError });
            }

            var result = await commands.CreateAfterGateAsync(
                caller.Context!.EmployeeId,
                ((MeetingDetailsMutationGateResult.Proceed)gate).Parent,
                createDocument!,
                cancellationToken);

            return result switch
            {
                MeetingDetailsCreateResult.Success success => Results.Created(
                    $"/api/v1/calendar/{calendarEntryId}/details",
                    success.Details),
                MeetingDetailsCreateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
                MeetingDetailsCreateResult.NotFound => Results.NotFound(),
                MeetingDetailsCreateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
                MeetingDetailsCreateResult.Conflict conflict => Results.Conflict(new { detail = conflict.Detail }),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
            };
        }
    }

    private static async Task<IResult> PatchAsync(
        Guid calendarEntryId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IMeetingDetailsCommandService commands,
        CancellationToken cancellationToken)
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
                return Results.Conflict(new { detail = "Parent calendar entry must be Scheduled to update meeting details." });
            case MeetingDetailsMutationGateResult.Proceed:
                break;
            default:
                return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }

        var jsonRead = await TryReadJsonDocumentAsync(request, cancellationToken);
        if (jsonRead.FailureDetail is not null)
        {
            await commands.AbortMutationAsync(cancellationToken);
            return Results.BadRequest(new { detail = jsonRead.FailureDetail });
        }

        var patchJson = jsonRead.Document
            ?? throw new InvalidOperationException("Meeting Details patch JSON document was expected.");
        using (patchJson)
        {
            if (!MeetingDetailsPatchJsonParser.TryParse(
                    patchJson.RootElement,
                    out var patchDocument,
                    out var parseError))
            {
                await commands.AbortMutationAsync(cancellationToken);
                return Results.BadRequest(new { detail = parseError });
            }

            var result = await commands.UpdateAfterGateAsync(
                caller.Context!.EmployeeId,
                ((MeetingDetailsMutationGateResult.Proceed)gate).Parent,
                patchDocument!,
                cancellationToken);

            return result switch
            {
                MeetingDetailsUpdateResult.Success success => Results.Ok(success.Details),
                MeetingDetailsUpdateResult.NoOp noOp => Results.Ok(noOp.Details),
                MeetingDetailsUpdateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
                MeetingDetailsUpdateResult.NotFound => Results.NotFound(),
                MeetingDetailsUpdateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
                MeetingDetailsUpdateResult.ConcurrencyConflict => Results.Conflict(
                    new { detail = "The meeting details were modified by another request." }),
                MeetingDetailsUpdateResult.Conflict conflict => Results.Conflict(new { detail = conflict.Detail }),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
            };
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
