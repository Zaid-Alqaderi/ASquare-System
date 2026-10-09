using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Leave.Application;
using A.Square.InternalSystem.Leave.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Leave.Api;

public static class LeaveModuleExtensions
{
    public static IServiceCollection AddLeaveModule(this IServiceCollection services) =>
        services.AddLeaveInfrastructure();

    public static IEndpointRouteBuilder MapLeaveEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/leave").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
        group.MapGet(string.Empty, ListAsync);
        group.MapGet("/availability", GetAvailabilityAsync);
        group.MapGet("/{leaveRequestId:guid}", GetByIdAsync);
        group.MapPost(string.Empty, CreateAsync);
        group.MapPost("/{leaveRequestId:guid}/decide", DecideAsync);
        group.MapPost("/{leaveRequestId:guid}/resubmit", ResubmitAsync);
        group.MapPost("/{leaveRequestId:guid}/cancel", CancelAsync);
        return app;
    }

    private static async Task<IResult> ListAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ILeaveQueryService queries,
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

        var result = await queries.ListAsync(caller.Context!, listQuery, cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetAvailabilityAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ILeaveAvailabilityQueryService availability,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!request.Query.TryGetValue("date", out var dateValues) ||
            dateValues.Count != 1 ||
            !DateOnly.TryParse(dateValues[0], out var date))
        {
            return Results.BadRequest(new { detail = "date must be supplied once as yyyy-MM-dd." });
        }

        if (!request.Query.TryGetValue("employeeIds", out var idsValues) || idsValues.Count != 1)
        {
            return Results.BadRequest(new { detail = "employeeIds must be supplied once as a comma-separated list of UUIDs." });
        }

        var employeeIds = new List<Guid>();
        foreach (var raw in idsValues[0]!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Guid.TryParse(raw, out var employeeId))
            {
                return Results.BadRequest(new { detail = "employeeIds must contain only valid UUIDs." });
            }

            employeeIds.Add(employeeId);
        }

        var result = await availability.GetAvailabilityAsync(employeeIds, date, cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid leaveRequestId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ILeaveQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetByIdAsync(caller.Context!, leaveRequestId, cancellationToken);
        return result switch
        {
            LeaveGetResult.Success success => Results.Ok(success.Request),
            _ => Results.NotFound(),
        };
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ILeaveCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!LeaveBodyJsonParser.TryParseCreate(json.Document!.RootElement, out var document, out var parseError) || document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.CreateAsync(caller.Context!, document, cancellationToken);
        return result switch
        {
            LeaveCreateResult.Success success => Results.Created($"/api/v1/leave/{success.Request.Id}", success.Request),
            LeaveCreateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            LeaveCreateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> DecideAsync(
        Guid leaveRequestId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ILeaveCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!LeaveBodyJsonParser.TryParseDecision(json.Document!.RootElement, out var document, out var parseError) || document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.DecideAsync(caller.Context!, leaveRequestId, document, cancellationToken);
        return result switch
        {
            LeaveDecisionResult.Success success => Results.Ok(success.Request),
            LeaveDecisionResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            LeaveDecisionResult.NotFound => Results.NotFound(),
            LeaveDecisionResult.ConcurrencyConflict => Results.Conflict(new { detail = "The leave request was modified by another request." }),
            LeaveDecisionResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> ResubmitAsync(
        Guid leaveRequestId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ILeaveCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!LeaveBodyJsonParser.TryParseResubmit(json.Document!.RootElement, out var document, out var parseError) || document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.ResubmitAsync(caller.Context!, leaveRequestId, document, cancellationToken);
        return result switch
        {
            LeaveResubmitResult.Success success => Results.Ok(success.Request),
            LeaveResubmitResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            LeaveResubmitResult.NotFound => Results.NotFound(),
            LeaveResubmitResult.ConcurrencyConflict => Results.Conflict(new { detail = "The leave request was modified by another request." }),
            LeaveResubmitResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> CancelAsync(
        Guid leaveRequestId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ILeaveCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!LeaveBodyJsonParser.TryParseCancel(json.Document!.RootElement, out var rowVersion, out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.CancelAsync(caller.Context!, leaveRequestId, new LeaveCancelDocument(rowVersion), cancellationToken);
        return result switch
        {
            LeaveCancelResult.Success success => Results.Ok(success.Request),
            LeaveCancelResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            LeaveCancelResult.NotFound => Results.NotFound(),
            LeaveCancelResult.ConcurrencyConflict => Results.Conflict(new { detail = "The leave request was modified by another request." }),
            LeaveCancelResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static bool TryParseListQuery(HttpRequest request, out LeaveListQuery query, out string error)
    {
        query = new LeaveListQuery("mine", 1, LeaveFieldNormalization.DefaultPageSize);
        error = string.Empty;

        var scope = "mine";
        if (request.Query.TryGetValue("scope", out var scopeValues))
        {
            if (scopeValues.Count != 1)
            {
                error = "scope must be supplied at most once.";
                return false;
            }

            scope = scopeValues[0];
            if (scope != "mine" && scope != "pendingApproval" && scope != "all")
            {
                error = "scope must be one of mine, pendingApproval, all.";
                return false;
            }
        }

        var page = 1;
        if (request.Query.TryGetValue("page", out var pageValues))
        {
            if (pageValues.Count != 1 || !int.TryParse(pageValues[0], out page) || page < 1)
            {
                error = "page must be a positive integer.";
                return false;
            }
        }

        var pageSize = LeaveFieldNormalization.DefaultPageSize;
        if (request.Query.TryGetValue("pageSize", out var pageSizeValues))
        {
            if (pageSizeValues.Count != 1 ||
                !int.TryParse(pageSizeValues[0], out pageSize) ||
                pageSize < 1 ||
                pageSize > LeaveFieldNormalization.MaxPageSize)
            {
                error = $"pageSize must be between 1 and {LeaveFieldNormalization.MaxPageSize}.";
                return false;
            }
        }

        query = new LeaveListQuery(scope!, page, pageSize);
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
        if (context is null || !string.Equals(context.EmploymentStatus, "Active", StringComparison.Ordinal))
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

    private sealed record CallerResolution(CurrentEmployeeAuthorizationContext? Context, IResult? Failure);

    private sealed record JsonReadResult(JsonDocument? Document, string? FailureDetail);
}
