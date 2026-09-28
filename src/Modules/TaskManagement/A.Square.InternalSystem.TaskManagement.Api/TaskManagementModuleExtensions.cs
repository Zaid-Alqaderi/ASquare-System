using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.TaskManagement.Application;
using A.Square.InternalSystem.TaskManagement.Domain;
using A.Square.InternalSystem.TaskManagement.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.TaskManagement.Api;

public static class TaskManagementModuleExtensions
{
    public static IServiceCollection AddTaskManagementModule(this IServiceCollection services) =>
        services.AddTaskManagementInfrastructure();

    public static IEndpointRouteBuilder MapTaskManagementEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/tasks").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
        group.MapGet(string.Empty, ListAsync);
        group.MapGet("/{taskId:guid}", GetByIdAsync);
        group.MapPost(string.Empty, CreateAsync);
        group.MapPatch("/{taskId:guid}", UpdateAsync);
        group.MapPost("/{taskId:guid}/cancel", CancelAsync);
        group.MapPost("/{taskId:guid}/archive", ArchiveAsync);
        group.MapPost("/{taskId:guid}/restore", RestoreAsync);
        group.MapPost("/{taskId:guid}/assignments/{assignmentId:guid}/accept", AcceptAsync);
        group.MapPost("/{taskId:guid}/assignments/{assignmentId:guid}/reject", RejectAsync);
        group.MapPost("/{taskId:guid}/assignments/{assignmentId:guid}/start", StartAsync);
        group.MapPost("/{taskId:guid}/assignments/{assignmentId:guid}/complete", CompleteAsync);
        group.MapPost("/{taskId:guid}/assignments/{assignmentId:guid}/withdraw", WithdrawAsync);
        group.MapPost("/{taskId:guid}/assignments/{assignmentId:guid}/replace", ReplaceAsync);
        return app;
    }

    private static async Task<IResult> ListAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementQueryService queries,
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

    private static async Task<IResult> GetByIdAsync(
        Guid taskId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetByIdAsync(caller.Context!, taskId, cancellationToken);
        return result switch
        {
            TaskGetResult.Success success => Results.Ok(success.Task),
            _ => Results.NotFound(),
        };
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateCreateAccessAsync(caller.Context!, cancellationToken);
        if (preAuth is TaskPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!TaskManagementBodyJsonParser.TryParseCreate(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.CreateAsync(caller.Context!, document, correlationId, cancellationToken);
        return result switch
        {
            TaskCreateResult.Success success => Results.Created($"/api/v1/tasks/{success.Task.Id}", success.Task),
            TaskCreateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            TaskCreateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> UpdateAsync(
        Guid taskId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(
            caller.Context!,
            taskId,
            TaskMutationKind.Update,
            assignmentId: null,
            cancellationToken);
        if (preAuth is TaskPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is TaskPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!TaskManagementBodyJsonParser.TryParseUpdate(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.UpdateAsync(caller.Context!, taskId, document, correlationId, cancellationToken);
        return MapMutation(result);
    }

    private static Task<IResult> CancelAsync(
        Guid taskId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken) =>
        MutateWithRowVersionAsync(
            taskId,
            null,
            TaskMutationKind.Cancel,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            (ctx, id, version, correlation, ct) => commands.CancelAsync(ctx, id, version, correlation, ct),
            cancellationToken);

    private static Task<IResult> ArchiveAsync(
        Guid taskId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken) =>
        MutateWithRowVersionAsync(
            taskId,
            null,
            TaskMutationKind.Archive,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            (ctx, id, version, correlation, ct) => commands.ArchiveAsync(ctx, id, version, correlation, ct),
            cancellationToken);

    private static Task<IResult> RestoreAsync(
        Guid taskId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken) =>
        MutateWithRowVersionAsync(
            taskId,
            null,
            TaskMutationKind.Restore,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            (ctx, id, version, correlation, ct) => commands.RestoreAsync(ctx, id, version, correlation, ct),
            cancellationToken);

    private static Task<IResult> AcceptAsync(
        Guid taskId,
        Guid assignmentId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken) =>
        MutateAssignmentAsync(
            taskId,
            assignmentId,
            TaskMutationKind.Accept,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            (ctx, tId, aId, version, opId, correlation, ct) =>
                commands.AcceptAsync(ctx, tId, aId, version, opId, correlation, ct),
            cancellationToken);

    private static async Task<IResult> RejectAsync(
        Guid taskId,
        Guid assignmentId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(
            caller.Context!,
            taskId,
            TaskMutationKind.Reject,
            assignmentId,
            cancellationToken);
        if (preAuth is TaskPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is TaskPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!TryReadOperationId(request, out var operationId, out var headerError))
        {
            return Results.BadRequest(new { detail = headerError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!TaskManagementBodyJsonParser.TryParseReject(
                json.Document!.RootElement,
                out var rowVersion,
                out var reason,
                out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.RejectAsync(
            caller.Context!,
            taskId,
            assignmentId,
            rowVersion,
            reason,
            operationId,
            correlationId,
            cancellationToken);
        return MapMutation(result);
    }

    private static Task<IResult> StartAsync(
        Guid taskId,
        Guid assignmentId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken) =>
        MutateAssignmentAsync(
            taskId,
            assignmentId,
            TaskMutationKind.Start,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            (ctx, tId, aId, version, opId, correlation, ct) =>
                commands.StartAsync(ctx, tId, aId, version, opId, correlation, ct),
            cancellationToken);

    private static Task<IResult> CompleteAsync(
        Guid taskId,
        Guid assignmentId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken) =>
        MutateAssignmentAsync(
            taskId,
            assignmentId,
            TaskMutationKind.Complete,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            (ctx, tId, aId, version, opId, correlation, ct) =>
                commands.CompleteAsync(ctx, tId, aId, version, opId, correlation, ct),
            cancellationToken);

    private static Task<IResult> WithdrawAsync(
        Guid taskId,
        Guid assignmentId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken) =>
        MutateAssignmentAsync(
            taskId,
            assignmentId,
            TaskMutationKind.Withdraw,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            (ctx, tId, aId, version, opId, correlation, ct) =>
                commands.WithdrawAsync(ctx, tId, aId, version, opId, correlation, ct),
            cancellationToken);

    private static async Task<IResult> ReplaceAsync(
        Guid taskId,
        Guid assignmentId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(
            caller.Context!,
            taskId,
            TaskMutationKind.Replace,
            assignmentId,
            cancellationToken);
        if (preAuth is TaskPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is TaskPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!TryReadOperationId(request, out var operationId, out var headerError))
        {
            return Results.BadRequest(new { detail = headerError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!TaskManagementBodyJsonParser.TryParseReplace(
                json.Document!.RootElement,
                out var rowVersion,
                out var newAssignee,
                out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.ReplaceAsync(
            caller.Context!,
            taskId,
            assignmentId,
            rowVersion,
            newAssignee,
            operationId,
            correlationId,
            cancellationToken);
        return MapMutation(result);
    }

    private static async Task<IResult> MutateWithRowVersionAsync(
        Guid taskId,
        Guid? assignmentId,
        TaskMutationKind kind,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        Func<CurrentEmployeeAuthorizationContext, Guid, Guid, Guid, CancellationToken, Task<TaskMutationResult>> action,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(
            caller.Context!,
            taskId,
            kind,
            assignmentId,
            cancellationToken);
        if (preAuth is TaskPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is TaskPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!TaskManagementBodyJsonParser.TryParseRowVersionOnly(
                json.Document!.RootElement,
                out var rowVersion,
                out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await action(caller.Context!, taskId, rowVersion, correlationId, cancellationToken);
        return MapMutation(result);
    }

    private static async Task<IResult> MutateAssignmentAsync(
        Guid taskId,
        Guid assignmentId,
        TaskMutationKind kind,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        ITaskManagementCommandService commands,
        Func<CurrentEmployeeAuthorizationContext, Guid, Guid, Guid, Guid, Guid, CancellationToken, Task<TaskMutationResult>> action,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(
            caller.Context!,
            taskId,
            kind,
            assignmentId,
            cancellationToken);
        if (preAuth is TaskPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is TaskPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!TryReadOperationId(request, out var operationId, out var headerError))
        {
            return Results.BadRequest(new { detail = headerError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!TaskManagementBodyJsonParser.TryParseRowVersionOnly(
                json.Document!.RootElement,
                out var rowVersion,
                out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await action(
            caller.Context!,
            taskId,
            assignmentId,
            rowVersion,
            operationId,
            correlationId,
            cancellationToken);
        return MapMutation(result);
    }

    private static bool TryParseListQuery(HttpRequest request, out TaskListQuery query, out string error)
    {
        query = new TaskListQuery(
            1,
            TaskManagementFieldNormalization.DefaultPageSize,
            false,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null);
        error = string.Empty;

        if (!TryReadSingle(request, "page", out var pageRaw, out error) ||
            !TryReadSingle(request, "pageSize", out var pageSizeRaw, out error) ||
            !TryReadSingle(request, "includeArchived", out var includeArchivedRaw, out error) ||
            !TryReadSingle(request, "priority", out var priorityRaw, out error) ||
            !TryReadSingle(request, "timelineStatus", out var timelineRaw, out error) ||
            !TryReadSingle(request, "assignmentStatus", out var assignmentStatusRaw, out error) ||
            !TryReadSingle(request, "assigneeEmployeeId", out var assigneeRaw, out error) ||
            !TryReadSingle(request, "departmentId", out var departmentRaw, out error) ||
            !TryReadSingle(request, "deadlineFrom", out var deadlineFromRaw, out error) ||
            !TryReadSingle(request, "deadlineTo", out var deadlineToRaw, out error) ||
            !TryReadSingle(request, "projectId", out var projectRaw, out error))
        {
            return false;
        }

        if (!TryParsePositiveInt(pageRaw, 1, 1, int.MaxValue, "page", out var page, out error) ||
            !TryParsePositiveInt(
                pageSizeRaw,
                TaskManagementFieldNormalization.DefaultPageSize,
                1,
                TaskManagementFieldNormalization.MaxPageSize,
                "pageSize",
                out var pageSize,
                out error))
        {
            return false;
        }

        var includeArchived = false;
        if (includeArchivedRaw is not null && !bool.TryParse(includeArchivedRaw, out includeArchived))
        {
            error = "includeArchived must be a boolean.";
            return false;
        }

        string? priority = null;
        if (priorityRaw is not null)
        {
            if (!TaskPriorities.All.Contains(priorityRaw))
            {
                error = "priority is invalid.";
                return false;
            }

            priority = priorityRaw;
        }

        string? timelineStatus = null;
        if (timelineRaw is not null)
        {
            if (!TaskTimelineStatuses.All.Contains(timelineRaw))
            {
                error = "timelineStatus is invalid.";
                return false;
            }

            timelineStatus = timelineRaw;
        }

        string? assignmentStatus = null;
        if (assignmentStatusRaw is not null)
        {
            if (!TaskAssignmentStatuses.All.Contains(assignmentStatusRaw))
            {
                error = "assignmentStatus is invalid.";
                return false;
            }

            assignmentStatus = assignmentStatusRaw;
        }

        Guid? assigneeEmployeeId = null;
        if (assigneeRaw is not null)
        {
            if (!Guid.TryParse(assigneeRaw, out var parsed) || parsed == Guid.Empty)
            {
                error = "assigneeEmployeeId must be a UUID.";
                return false;
            }

            assigneeEmployeeId = parsed;
        }

        Guid? departmentId = null;
        if (departmentRaw is not null)
        {
            if (!Guid.TryParse(departmentRaw, out var parsed) || parsed == Guid.Empty)
            {
                error = "departmentId must be a UUID.";
                return false;
            }

            departmentId = parsed;
        }

        DateTimeOffset? deadlineFrom = null;
        if (deadlineFromRaw is not null)
        {
            if (!TaskManagementFieldNormalization.TryParseRfc3339UtcInstant(
                    deadlineFromRaw,
                    "deadlineFrom",
                    out var parsed,
                    out error))
            {
                return false;
            }

            deadlineFrom = parsed;
        }

        DateTimeOffset? deadlineTo = null;
        if (deadlineToRaw is not null)
        {
            if (!TaskManagementFieldNormalization.TryParseRfc3339UtcInstant(
                    deadlineToRaw,
                    "deadlineTo",
                    out var parsed,
                    out error))
            {
                return false;
            }

            deadlineTo = parsed;
        }

        if (deadlineFrom is not null && deadlineTo is not null && deadlineFrom > deadlineTo)
        {
            error = "deadlineFrom must be less than or equal to deadlineTo.";
            return false;
        }

        if (!TaskManagementFieldNormalization.TryGetSkipOffset(page, pageSize, out _, out error))
        {
            return false;
        }

        Guid? projectId = null;
        if (projectRaw is not null)
        {
            if (!Guid.TryParse(projectRaw, out var parsed) || parsed == Guid.Empty)
            {
                error = "projectId must be a UUID.";
                return false;
            }

            projectId = parsed;
        }

        query = new TaskListQuery(
            page,
            pageSize,
            includeArchived,
            priority,
            timelineStatus,
            assignmentStatus,
            assigneeEmployeeId,
            departmentId,
            deadlineFrom,
            deadlineTo,
            projectId);
        return true;
    }

    private static bool TryReadSingle(HttpRequest request, string key, out string? value, out string error)
    {
        value = null;
        error = string.Empty;
        if (!request.Query.TryGetValue(key, out var values))
        {
            return true;
        }

        if (values.Count != 1)
        {
            error = $"{key} must be supplied at most once.";
            return false;
        }

        value = values[0];
        return true;
    }

    private static bool TryParsePositiveInt(
        string? raw,
        int defaultValue,
        int min,
        int max,
        string fieldName,
        out int value,
        out string error)
    {
        value = defaultValue;
        error = string.Empty;
        if (raw is null)
        {
            return true;
        }

        if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out value) ||
            value < min ||
            value > max)
        {
            error = $"{fieldName} must be between {min} and {max}.";
            return false;
        }

        return true;
    }

    private static bool TryReadOperationId(HttpRequest request, out Guid operationId, out string error)
    {
        operationId = Guid.Empty;
        error = string.Empty;
        if (!request.Headers.TryGetValue("X-Operation-Id", out var values) || values.Count != 1)
        {
            error = "X-Operation-Id header is required.";
            return false;
        }

        var raw = values[0];
        if (string.IsNullOrWhiteSpace(raw) || !Guid.TryParse(raw, out operationId) || operationId == Guid.Empty)
        {
            error = "X-Operation-Id must be a nonempty UUID.";
            return false;
        }

        return true;
    }

    private static Guid ReadOrCreateCorrelationId(HttpRequest request)
    {
        if (request.Headers.TryGetValue("X-Correlation-Id", out var values) &&
            values.Count == 1 &&
            Guid.TryParse(values[0], out var parsed) &&
            parsed != Guid.Empty)
        {
            return parsed;
        }

        return Guid.NewGuid();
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

    private static IResult MapMutation(TaskMutationResult result) =>
        result switch
        {
            TaskMutationResult.Success success => Results.Ok(success.Task),
            TaskMutationResult.NoOp noOp => Results.Ok(noOp.Task),
            TaskMutationResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            TaskMutationResult.DomainConflict conflict => Results.UnprocessableEntity(new { detail = conflict.Detail }),
            TaskMutationResult.NotFound => Results.NotFound(),
            TaskMutationResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The task was modified by another request." }),
            TaskMutationResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private sealed record CallerResolution(CurrentEmployeeAuthorizationContext? Context, IResult? Failure);

    private sealed record JsonReadResult(JsonDocument? Document, string? FailureDetail);
}
