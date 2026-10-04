using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.Projects.Domain;
using A.Square.InternalSystem.Projects.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Projects.Api;

public static class ProjectsModuleExtensions
{
    public static IServiceCollection AddProjectsModule(this IServiceCollection services) =>
        services.AddProjectsInfrastructure();

    public static IEndpointRouteBuilder MapProjectsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/projects").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
        group.MapGet(string.Empty, ListAsync);
        group.MapPost(string.Empty, CreateAsync);
        group.MapGet("/{projectId:guid}/overview", GetOverviewAsync);
        group.MapGet("/{projectId:guid}/board", GetBoardAsync);
        group.MapPatch("/board/cards/{taskId:guid}/move", MoveCardAsync);
        group.MapPost("/{projectId:guid}/board/columns", AddColumnAsync);
        group.MapPatch("/{projectId:guid}/board/columns/reorder", ReorderColumnsAsync);
        group.MapPatch("/{projectId:guid}/board/columns/{columnId:guid}", RenameColumnAsync);
        group.MapDelete("/{projectId:guid}/board/columns/{columnId:guid}", DeleteColumnAsync);
        group.MapGet("/{projectId:guid}/docs", GetDocsAsync);
        group.MapGet("/{projectId:guid}/files", GetFilesAsync);
        group.MapGet("/{projectId:guid}/members", GetMembersAsync);
        group.MapPost("/{projectId:guid}/members", AddMemberAsync);
        group.MapDelete("/{projectId:guid}/members/{employeeId:guid}", RemoveMemberAsync);
        group.MapGet("/{projectId:guid}/chat", GetChatAsync);
        group.MapPatch("/{projectId:guid}/rename", RenameAsync);
        group.MapPost("/{projectId:guid}/cancel", CancelAsync);
        group.MapPost("/{projectId:guid}/archive", ArchiveAsync);
        group.MapPost("/{projectId:guid}/restore", RestoreAsync);
        return app;
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null) return caller.Failure;

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null) return Results.BadRequest(new { detail = json.FailureDetail });
        if (!ProjectsBodyJsonParser.TryParseCreate(json.Document!.RootElement, out var document, out var parseError) || document is null)
            return Results.BadRequest(new { detail = parseError });
        if (!ProjectsAuthorization.CanCreate(caller.Context!, document.DepartmentId))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        var result = await commands.CreateAsync(caller.Context!, document, ReadOrCreateCorrelationId(request), cancellationToken);
        return result switch
        {
            ProjectCreateResult.Success success => Results.Created($"/api/v1/projects/{success.Project.Id}/overview", success.Project),
            ProjectCreateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            ProjectCreateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> ListAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsQueryService queries,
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

    private static bool TryParseListQuery(HttpRequest request, out ProjectListQuery query, out string error)
    {
        query = new ProjectListQuery(1, 100, null, null, false);
        error = string.Empty;

        if (!TryReadSingle(request, "page", out var pageRaw, out error) ||
            !TryReadSingle(request, "pageSize", out var pageSizeRaw, out error) ||
            !TryReadSingle(request, "status", out var statusRaw, out error) ||
            !TryReadSingle(request, "departmentId", out var departmentRaw, out error) ||
            !TryReadSingle(request, "includeArchived", out var includeArchivedRaw, out error))
        {
            return false;
        }

        var page = 1;
        if (pageRaw is not null &&
            (!int.TryParse(pageRaw, NumberStyles.None, CultureInfo.InvariantCulture, out page) || page < 1))
        {
            error = "page must be an integer greater than or equal to 1.";
            return false;
        }

        var pageSize = 100;
        if (pageSizeRaw is not null &&
            (!int.TryParse(pageSizeRaw, NumberStyles.None, CultureInfo.InvariantCulture, out pageSize) ||
             pageSize is < 1 or > 100))
        {
            error = "pageSize must be an integer between 1 and 100.";
            return false;
        }

        string? status = null;
        if (statusRaw is not null)
        {
            if (!ProjectStatuses.All.Contains(statusRaw))
            {
                error = "status is invalid.";
                return false;
            }

            status = statusRaw;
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

        var includeArchived = false;
        if (includeArchivedRaw is not null && !bool.TryParse(includeArchivedRaw, out includeArchived))
        {
            error = "includeArchived must be a boolean.";
            return false;
        }

        query = new ProjectListQuery(page, pageSize, status, departmentId, includeArchived);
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

    private static async Task<IResult> GetOverviewAsync(
        Guid projectId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetOverviewAsync(caller.Context!, projectId, cancellationToken);
        return MapQuery(result);
    }

    private static async Task<IResult> GetBoardAsync(
        Guid projectId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetBoardAsync(caller.Context!, projectId, cancellationToken);
        return MapQuery(result);
    }

    private static async Task<IResult> GetDocsAsync(
        Guid projectId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetDocsAsync(caller.Context!, projectId, cancellationToken);
        return MapQuery(result);
    }

    private static async Task<IResult> GetFilesAsync(
        Guid projectId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetFilesAsync(caller.Context!, projectId, cancellationToken);
        return MapQuery(result);
    }

    private static async Task<IResult> GetMembersAsync(
        Guid projectId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetMembersAsync(caller.Context!, projectId, cancellationToken);
        return MapQuery(result);
    }

    private static async Task<IResult> GetChatAsync(
        Guid projectId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetChatAsync(caller.Context!, projectId, cancellationToken);
        return MapQuery(result);
    }

    private static async Task<IResult> RenameAsync(
        Guid projectId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateProjectMutationAccessAsync(
            caller.Context!,
            projectId,
            ProjectMutationKind.Rename,
            cancellationToken);
        if (preAuth is ProjectPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is ProjectPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!ProjectsBodyJsonParser.TryParseRename(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.RenameAsync(caller.Context!, projectId, document, correlationId, cancellationToken);
        return MapMutation(result);
    }

    private static Task<IResult> CancelAsync(
        Guid projectId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(projectId, request, identityAccessor, employeeResolver, commands,
            ProjectMutationKind.Cancel, cancellationToken);

    private static Task<IResult> ArchiveAsync(
        Guid projectId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(projectId, request, identityAccessor, employeeResolver, commands,
            ProjectMutationKind.Archive, cancellationToken);

    private static Task<IResult> RestoreAsync(
        Guid projectId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(projectId, request, identityAccessor, employeeResolver, commands,
            ProjectMutationKind.Restore, cancellationToken);

    private static async Task<IResult> ChangeLifecycleAsync(
        Guid projectId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        ProjectMutationKind kind,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateProjectMutationAccessAsync(
            caller.Context!, projectId, kind, cancellationToken);
        if (preAuth is ProjectPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }
        if (preAuth is ProjectPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }
        if (!ProjectsBodyJsonParser.TryParseLifecycle(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = kind switch
        {
            ProjectMutationKind.Cancel => await commands.CancelAsync(caller.Context!, projectId, document, correlationId, cancellationToken),
            ProjectMutationKind.Archive => await commands.ArchiveAsync(caller.Context!, projectId, document, correlationId, cancellationToken),
            ProjectMutationKind.Restore => await commands.RestoreAsync(caller.Context!, projectId, document, correlationId, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
        return MapMutation(result);
    }

    private static async Task<IResult> AddMemberAsync(
        Guid projectId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateProjectMutationAccessAsync(
            caller.Context!,
            projectId,
            ProjectMutationKind.AddMember,
            cancellationToken);
        if (preAuth is ProjectPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is ProjectPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!ProjectsBodyJsonParser.TryParseAddMember(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.AddMemberAsync(caller.Context!, projectId, document, correlationId, cancellationToken);
        return MapMutation(result);
    }

    private static async Task<IResult> RemoveMemberAsync(
        Guid projectId,
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateProjectMutationAccessAsync(
            caller.Context!,
            projectId,
            ProjectMutationKind.RemoveMember,
            cancellationToken);
        if (preAuth is ProjectPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is ProjectPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.RemoveMemberAsync(caller.Context!, projectId, employeeId, correlationId, cancellationToken);
        return MapMutation(result);
    }

    private static async Task<IResult> MoveCardAsync(
        Guid taskId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateTaskMoveAccessAsync(caller.Context!, taskId, cancellationToken);
        if (preAuth is ProjectPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is ProjectPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!ProjectsBodyJsonParser.TryParseMoveCard(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.MoveCardAsync(caller.Context!, taskId, document, correlationId, cancellationToken);
        return MapMutation(result);
    }

    private static async Task<IResult> AddColumnAsync(
        Guid projectId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateProjectMutationAccessAsync(
            caller.Context!,
            projectId,
            ProjectMutationKind.AddColumn,
            cancellationToken);
        if (preAuth is ProjectPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is ProjectPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!ProjectsBodyJsonParser.TryParseAddColumn(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.AddColumnAsync(caller.Context!, projectId, document, correlationId, cancellationToken);
        return result is ProjectColumnMutationResult.Success success
            ? Results.Created($"/api/v1/projects/{projectId}/board/columns/{success.Column.Id}", success.Column)
            : MapColumnMutation(result);
    }

    private static async Task<IResult> RenameColumnAsync(
        Guid projectId,
        Guid columnId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateProjectMutationAccessAsync(
            caller.Context!,
            projectId,
            ProjectMutationKind.RenameColumn,
            cancellationToken);
        if (preAuth is ProjectPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is ProjectPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!ProjectsBodyJsonParser.TryParseRenameColumn(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.RenameColumnAsync(caller.Context!, projectId, columnId, document, correlationId, cancellationToken);
        return MapColumnMutation(result);
    }

    private static async Task<IResult> ReorderColumnsAsync(
        Guid projectId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateProjectMutationAccessAsync(
            caller.Context!,
            projectId,
            ProjectMutationKind.ReorderColumns,
            cancellationToken);
        if (preAuth is ProjectPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is ProjectPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!ProjectsBodyJsonParser.TryParseReorderColumns(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.ReorderColumnsAsync(caller.Context!, projectId, document, correlationId, cancellationToken);
        return MapReorderColumns(result);
    }

    private static async Task<IResult> DeleteColumnAsync(
        Guid projectId,
        Guid columnId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProjectsCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateProjectMutationAccessAsync(
            caller.Context!,
            projectId,
            ProjectMutationKind.DeleteColumn,
            cancellationToken);
        if (preAuth is ProjectPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is ProjectPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.DeleteColumnAsync(caller.Context!, projectId, columnId, correlationId, cancellationToken);
        return MapMutation(result);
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

    private static IResult MapQuery<T>(ProjectQueryResult<T> result) =>
        result switch
        {
            ProjectQueryResult<T>.Success success => Results.Ok(success.Value),
            _ => Results.NotFound(),
        };

    private static IResult MapColumnMutation(ProjectColumnMutationResult result) =>
        result switch
        {
            ProjectColumnMutationResult.Success success => Results.Ok(success.Column),
            ProjectColumnMutationResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            ProjectColumnMutationResult.DomainConflict conflict => Results.UnprocessableEntity(new { detail = conflict.Detail }),
            ProjectColumnMutationResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The column was modified by another request." }),
            ProjectColumnMutationResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            ProjectColumnMutationResult.NotFound => Results.NotFound(),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private static IResult MapReorderColumns(ProjectReorderColumnsResult result) =>
        result switch
        {
            ProjectReorderColumnsResult.Success success => Results.Ok(new { columns = success.Columns }),
            ProjectReorderColumnsResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            ProjectReorderColumnsResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            ProjectReorderColumnsResult.NotFound => Results.NotFound(),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private static IResult MapMutation(ProjectMutationResult result) =>
        result switch
        {
            ProjectMutationResult.Success => Results.NoContent(),
            ProjectMutationResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            ProjectMutationResult.DomainConflict conflict => Results.UnprocessableEntity(new { detail = conflict.Detail }),
            ProjectMutationResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The project was modified by another request." }),
            ProjectMutationResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            ProjectMutationResult.NotFound => Results.NotFound(),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private static async Task<(JsonDocument? Document, string? FailureDetail)> ReadJsonAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = new MemoryStream();
            await request.Body.CopyToAsync(stream, cancellationToken);
            if (stream.Length == 0)
            {
                return (null, "Request body is required.");
            }

            stream.Position = 0;
            var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return (document, null);
        }
        catch (JsonException)
        {
            return (null, "Request body must be valid JSON.");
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

    private sealed record CallerResolution(CurrentEmployeeAuthorizationContext? Context, IResult? Failure);
}
