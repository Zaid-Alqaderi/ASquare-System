using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FilesRepository.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FilesRepository.Api;

public static class FilesRepositoryModuleExtensions
{
    private static readonly HashSet<string> UploadFormFields = new(StringComparer.Ordinal)
    {
        "file",
        "displayName",
        "description",
        "projectId",
        "visibilityChannel",
        "departmentId",
    };

    private static readonly HashSet<string> ReplaceFormFields = new(StringComparer.Ordinal)
    {
        "file",
        "rowVersion",
    };

    public static IServiceCollection AddFilesRepositoryModule(this IServiceCollection services)
    {
        services.AddFilesRepositoryInfrastructure();
        services.AddOptions<FormOptions>()
            .PostConfigure(options =>
            {
                options.MultipartBodyLengthLimit = FilesRepositoryUploadPolicy.MaxMultipartRequestBodyBytes;
                options.ValueLengthLimit = Math.Max(options.ValueLengthLimit, 16 * 1024);
                options.MultipartHeadersLengthLimit = Math.Max(options.MultipartHeadersLengthLimit, 16 * 1024);
            });
        services.AddOptions<KestrelServerOptions>()
            .PostConfigure(options =>
            {
                options.Limits.MaxRequestBodySize = FilesRepositoryUploadPolicy.MaxMultipartRequestBodyBytes;
            });
        return services;
    }

    public static IEndpointRouteBuilder MapFilesRepositoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/files").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
        group.MapGet(string.Empty, ListAsync);
        group.MapGet("/{repositoryFileId:guid}", GetByIdAsync);
        group.MapGet("/{repositoryFileId:guid}/versions", GetVersionsAsync);
        group.MapPost(string.Empty, UploadAsync);
        group.MapPatch("/{repositoryFileId:guid}", UpdateMetadataAsync);
        group.MapPost("/{repositoryFileId:guid}/replace", ReplaceAsync);
        group.MapPost("/{repositoryFileId:guid}/archive", ArchiveAsync);
        group.MapPost("/{repositoryFileId:guid}/restore", RestoreAsync);
        group.MapGet("/{repositoryFileId:guid}/download", DownloadAsync);

        group.MapGet("/links", ListExternalLinksAsync);
        group.MapPost("/links", CreateExternalLinkAsync);
        group.MapPatch("/links/{externalLinkId:guid}", UpdateExternalLinkAsync);
        group.MapPost("/links/{externalLinkId:guid}/archive", ArchiveExternalLinkAsync);
        group.MapPost("/links/{externalLinkId:guid}/restore", RestoreExternalLinkAsync);
        return app;
    }

    private static async Task<IResult> ListAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!TryParseListQuery(request, out var query, out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await queries.ListAsync(caller.Context!, query, cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid repositoryFileId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetByIdAsync(caller.Context!, repositoryFileId, cancellationToken);
        return result switch
        {
            FilesRepositoryGetResult.Success success => Results.Ok(success.File),
            _ => Results.NotFound(),
        };
    }

    private static async Task<IResult> GetVersionsAsync(
        Guid repositoryFileId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetVersionsAsync(caller.Context!, repositoryFileId, cancellationToken);
        return result switch
        {
            FilesRepositoryVersionsResult.Success success => Results.Ok(success.Versions),
            _ => Results.NotFound(),
        };
    }

    private static async Task<IResult> UploadAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!request.HasFormContentType)
        {
            return Results.BadRequest(new { detail = "Multipart form content is required." });
        }

        var form = await request.ReadFormAsync(cancellationToken);
        if (!TryValidateFormFields(form, UploadFormFields, out var formError))
        {
            return Results.BadRequest(new { detail = formError });
        }

        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
        {
            return Results.BadRequest(new { detail = "file is required and must not be empty." });
        }

        Guid? projectId = null;
        if (form.TryGetValue("projectId", out var projectIdValue))
        {
            var raw = projectIdValue.ToString();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                if (!Guid.TryParse(raw, out var parsed) || parsed == Guid.Empty)
                {
                    return Results.BadRequest(new { detail = "projectId must be a non-empty UUID." });
                }

                projectId = parsed;
            }
        }

        var visibilityChannel = RepositoryFileVisibilityChannel.General;
        if (form.TryGetValue("visibilityChannel", out var visibilityChannelValue))
        {
            var raw = visibilityChannelValue.ToString();
            if (!string.IsNullOrWhiteSpace(raw) &&
                !FilesRepositoryBodyJsonParser.TryParseVisibilityChannel(raw, out visibilityChannel))
            {
                return Results.BadRequest(new { detail = "visibilityChannel must be one of General, Department or AdministrationOnly." });
            }
        }

        Guid? visibilityDepartmentId = null;
        if (form.TryGetValue("departmentId", out var departmentIdValue))
        {
            var raw = departmentIdValue.ToString();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                if (!Guid.TryParse(raw, out var parsedDepartmentId) || parsedDepartmentId == Guid.Empty)
                {
                    return Results.BadRequest(new { detail = "departmentId must be a non-empty UUID." });
                }

                visibilityDepartmentId = parsedDepartmentId;
            }
        }

        if (visibilityChannel == RepositoryFileVisibilityChannel.Department && visibilityDepartmentId is null)
        {
            return Results.BadRequest(new { detail = "departmentId is required when visibilityChannel is Department." });
        }

        if (visibilityChannel != RepositoryFileVisibilityChannel.Department && visibilityDepartmentId is not null)
        {
            return Results.BadRequest(new { detail = "departmentId must not be supplied unless visibilityChannel is Department." });
        }

        await using var stream = file.OpenReadStream();
        var document = new RepositoryFileUploadDocument(
            form.TryGetValue("displayName", out var displayName) ? displayName.ToString() : null,
            form.TryGetValue("description", out var description) ? description.ToString() : null,
            file.FileName,
            file.ContentType,
            file.Length,
            stream,
            projectId,
            visibilityChannel,
            visibilityDepartmentId);

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.UploadAsync(caller.Context!, document, correlationId, cancellationToken);
        return result switch
        {
            FilesRepositoryUploadResult.Success success =>
                Results.Created($"/api/v1/files/{success.File.Id}", success.File),
            FilesRepositoryUploadResult.TooLarge => Results.StatusCode(StatusCodes.Status413PayloadTooLarge),
            FilesRepositoryUploadResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            FilesRepositoryUploadResult.RejectedContent rejected => Results.UnprocessableEntity(new { detail = rejected.Detail }),
            FilesRepositoryUploadResult.Unavailable => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
            FilesRepositoryUploadResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            FilesRepositoryUploadResult.NotFound => Results.NotFound(),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> UpdateMetadataAsync(
        Guid repositoryFileId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(
            caller.Context!,
            repositoryFileId,
            FilesRepositoryMutationKind.MetadataUpdate,
            cancellationToken);
        if (preAuth is FilesRepositoryPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is FilesRepositoryPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!FilesRepositoryBodyJsonParser.TryParseMetadataUpdate(
                json.Document!.RootElement,
                out var document,
                out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.UpdateMetadataAsync(caller.Context!, repositoryFileId, document, correlationId, cancellationToken);
        return MapMutation(result);
    }

    private static async Task<IResult> ReplaceAsync(
        Guid repositoryFileId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(
            caller.Context!,
            repositoryFileId,
            FilesRepositoryMutationKind.Replace,
            cancellationToken);
        if (preAuth is FilesRepositoryPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is FilesRepositoryPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!request.HasFormContentType)
        {
            return Results.BadRequest(new { detail = "Multipart form content is required." });
        }

        var form = await request.ReadFormAsync(cancellationToken);
        if (!TryValidateFormFields(form, ReplaceFormFields, out var formError))
        {
            return Results.BadRequest(new { detail = formError });
        }

        if (!Guid.TryParse(form["rowVersion"], out var rowVersion) || rowVersion == Guid.Empty)
        {
            return Results.BadRequest(new { detail = "rowVersion must be a non-empty UUID string." });
        }

        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
        {
            return Results.BadRequest(new { detail = "file is required and must not be empty." });
        }

        await using var stream = file.OpenReadStream();
        var document = new RepositoryFileReplaceDocument(
            rowVersion,
            file.FileName,
            file.ContentType,
            file.Length,
            stream);

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.ReplaceAsync(caller.Context!, repositoryFileId, document, correlationId, cancellationToken);
        return MapMutation(result);
    }

    private static Task<IResult> ArchiveAsync(
        Guid repositoryFileId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryCommandService commands,
        CancellationToken cancellationToken) =>
        MutateLifecycleAsync(
            repositoryFileId,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            FilesRepositoryMutationKind.Archive,
            cancellationToken);

    private static Task<IResult> RestoreAsync(
        Guid repositoryFileId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryCommandService commands,
        CancellationToken cancellationToken) =>
        MutateLifecycleAsync(
            repositoryFileId,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            FilesRepositoryMutationKind.Restore,
            cancellationToken);

    private static async Task<IResult> MutateLifecycleAsync(
        Guid repositoryFileId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryCommandService commands,
        FilesRepositoryMutationKind kind,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(
            caller.Context!,
            repositoryFileId,
            kind,
            cancellationToken);
        if (preAuth is FilesRepositoryPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is FilesRepositoryPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!FilesRepositoryBodyJsonParser.TryParseLifecycle(json.Document!.RootElement, out var rowVersion, out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = kind switch
        {
            FilesRepositoryMutationKind.Archive =>
                await commands.ArchiveAsync(caller.Context!, repositoryFileId, rowVersion, correlationId, cancellationToken),
            FilesRepositoryMutationKind.Restore =>
                await commands.RestoreAsync(caller.Context!, repositoryFileId, rowVersion, correlationId, cancellationToken),
            _ => throw new InvalidOperationException("Unsupported lifecycle mutation."),
        };
        return MapMutation(result);
    }

    private static async Task<IResult> DownloadAsync(
        Guid repositoryFileId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        Guid? versionId = null;
        if (request.Query.TryGetValue("versionId", out var versionValue) &&
            !string.IsNullOrWhiteSpace(versionValue))
        {
            if (!Guid.TryParse(versionValue, out var parsed) || parsed == Guid.Empty)
            {
                return Results.BadRequest(new { detail = "versionId must be a UUID when supplied." });
            }

            versionId = parsed;
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await queries.DownloadAsync(
            caller.Context!,
            repositoryFileId,
            versionId,
            correlationId,
            cancellationToken);
        return result switch
        {
            FilesRepositoryDownloadResult.Success success => CreateDownloadStreamResult(success.Download),
            FilesRepositoryDownloadResult.NotClean => Results.UnprocessableEntity(new { detail = "File is not clean." }),
            FilesRepositoryDownloadResult.Unavailable => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
            FilesRepositoryDownloadResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.NotFound(),
        };
    }

    private static IResult CreateDownloadStreamResult(RepositoryFileDownloadResult download) =>
        new NoStoreDownloadStreamResult(
            Results.Stream(
                download.Content,
                download.ContentType,
                fileDownloadName: SanitizeDownloadName(download.FileName),
                enableRangeProcessing: false));

    private sealed class NoStoreDownloadStreamResult(IResult inner) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers.CacheControl = "no-store";
            return inner.ExecuteAsync(httpContext);
        }
    }

    private static IResult MapMutation(FilesRepositoryMutationResult result) =>
        result switch
        {
            FilesRepositoryMutationResult.Success success => Results.Ok(success.File),
            FilesRepositoryMutationResult.NoOp noOp => Results.Ok(noOp.File),
            FilesRepositoryMutationResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            FilesRepositoryMutationResult.TooLarge => Results.StatusCode(StatusCodes.Status413PayloadTooLarge),
            FilesRepositoryMutationResult.InvalidLifecycle invalid => Results.UnprocessableEntity(new { detail = invalid.Detail }),
            FilesRepositoryMutationResult.NotClean => Results.UnprocessableEntity(
                new { detail = "The file did not pass the required safety scan." }),
            FilesRepositoryMutationResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            FilesRepositoryMutationResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The file was modified by another request." }),
            FilesRepositoryMutationResult.Unavailable => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
            FilesRepositoryMutationResult.NotFound => Results.NotFound(),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private static async Task<IResult> ListExternalLinksAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryExternalLinkQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!TryParseExternalLinkListQuery(request, out var query, out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await queries.ListAsync(caller.Context!, query, cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<IResult> CreateExternalLinkAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryExternalLinkCommandService commands,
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

        if (!FilesRepositoryBodyJsonParser.TryParseExternalLinkCreate(
                json.Document!.RootElement,
                out var document,
                out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.CreateAsync(caller.Context!, document, correlationId, cancellationToken);
        return result switch
        {
            FilesRepositoryExternalLinkCreateResult.Success success =>
                Results.Created($"/api/v1/files/links/{success.Link.Id}", success.Link),
            FilesRepositoryExternalLinkCreateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            FilesRepositoryExternalLinkCreateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> UpdateExternalLinkAsync(
        Guid externalLinkId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryExternalLinkCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(
            caller.Context!,
            externalLinkId,
            FilesRepositoryExternalLinkMutationKind.Update,
            cancellationToken);
        if (preAuth is FilesRepositoryExternalLinkPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is FilesRepositoryExternalLinkPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!FilesRepositoryBodyJsonParser.TryParseExternalLinkUpdate(
                json.Document!.RootElement,
                out var document,
                out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = await commands.UpdateAsync(caller.Context!, externalLinkId, document, correlationId, cancellationToken);
        return MapExternalLinkMutation(result);
    }

    private static Task<IResult> ArchiveExternalLinkAsync(
        Guid externalLinkId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryExternalLinkCommandService commands,
        CancellationToken cancellationToken) =>
        MutateExternalLinkLifecycleAsync(
            externalLinkId,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            FilesRepositoryExternalLinkMutationKind.Archive,
            cancellationToken);

    private static Task<IResult> RestoreExternalLinkAsync(
        Guid externalLinkId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryExternalLinkCommandService commands,
        CancellationToken cancellationToken) =>
        MutateExternalLinkLifecycleAsync(
            externalLinkId,
            request,
            identityAccessor,
            employeeResolver,
            commands,
            FilesRepositoryExternalLinkMutationKind.Restore,
            cancellationToken);

    private static async Task<IResult> MutateExternalLinkLifecycleAsync(
        Guid externalLinkId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IFilesRepositoryExternalLinkCommandService commands,
        FilesRepositoryExternalLinkMutationKind kind,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var preAuth = await commands.EvaluateMutationAccessAsync(caller.Context!, externalLinkId, kind, cancellationToken);
        if (preAuth is FilesRepositoryExternalLinkPreAuthResult.NotFound)
        {
            return Results.NotFound();
        }

        if (preAuth is FilesRepositoryExternalLinkPreAuthResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!FilesRepositoryBodyJsonParser.TryParseLifecycle(json.Document!.RootElement, out var rowVersion, out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var correlationId = ReadOrCreateCorrelationId(request);
        var result = kind switch
        {
            FilesRepositoryExternalLinkMutationKind.Archive =>
                await commands.ArchiveAsync(caller.Context!, externalLinkId, rowVersion, correlationId, cancellationToken),
            FilesRepositoryExternalLinkMutationKind.Restore =>
                await commands.RestoreAsync(caller.Context!, externalLinkId, rowVersion, correlationId, cancellationToken),
            _ => throw new InvalidOperationException("Unsupported external link lifecycle mutation."),
        };
        return MapExternalLinkMutation(result);
    }

    private static IResult MapExternalLinkMutation(FilesRepositoryExternalLinkMutationResult result) =>
        result switch
        {
            FilesRepositoryExternalLinkMutationResult.Success success => Results.Ok(success.Link),
            FilesRepositoryExternalLinkMutationResult.NoOp noOp => Results.Ok(noOp.Link),
            FilesRepositoryExternalLinkMutationResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            FilesRepositoryExternalLinkMutationResult.InvalidLifecycle invalid => Results.UnprocessableEntity(new { detail = invalid.Detail }),
            FilesRepositoryExternalLinkMutationResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            FilesRepositoryExternalLinkMutationResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The link was modified by another request." }),
            FilesRepositoryExternalLinkMutationResult.NotFound => Results.NotFound(),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private static bool TryParseExternalLinkListQuery(HttpRequest request, out RepositoryExternalLinkListQuery query, out string error)
    {
        query = default!;
        error = null!;
        var page = 1;
        var pageSize = 50;
        var includeArchived = false;

        if (request.Query.TryGetValue("page", out var pageValue) &&
            (!int.TryParse(pageValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out page) || page < 1))
        {
            error = "page must be an integer greater than or equal to 1.";
            return false;
        }

        if (request.Query.TryGetValue("pageSize", out var pageSizeValue) &&
            (!int.TryParse(pageSizeValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out pageSize) ||
             pageSize is < 1 or > 100))
        {
            error = "pageSize must be an integer between 1 and 100.";
            return false;
        }

        if (request.Query.TryGetValue("includeArchived", out var includeArchivedValue) &&
            !bool.TryParse(includeArchivedValue, out includeArchived))
        {
            error = "includeArchived must be true or false.";
            return false;
        }

        query = new RepositoryExternalLinkListQuery(page, pageSize, includeArchived);
        return true;
    }

    private static bool TryParseListQuery(HttpRequest request, out RepositoryFileListQuery query, out string error)
    {
        query = default!;
        error = null!;
        var page = 1;
        var pageSize = 50;
        var includeArchived = false;

        if (request.Query.TryGetValue("page", out var pageValue) &&
            (!int.TryParse(pageValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out page) || page < 1))
        {
            error = "page must be an integer greater than or equal to 1.";
            return false;
        }

        if (request.Query.TryGetValue("pageSize", out var pageSizeValue) &&
            (!int.TryParse(pageSizeValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out pageSize) ||
             pageSize is < 1 or > 100))
        {
            error = "pageSize must be an integer between 1 and 100.";
            return false;
        }

        if (request.Query.TryGetValue("includeArchived", out var includeArchivedValue) &&
            !bool.TryParse(includeArchivedValue, out includeArchived))
        {
            error = "includeArchived must be true or false.";
            return false;
        }

        Guid? projectId = null;
        if (request.Query.TryGetValue("projectId", out var projectIdValue))
        {
            if (!Guid.TryParse(projectIdValue, out var parsed) || parsed == Guid.Empty)
            {
                error = "projectId must be a UUID.";
                return false;
            }

            projectId = parsed;
        }

        query = new RepositoryFileListQuery(page, pageSize, includeArchived, projectId);
        return true;
    }

    private static bool TryValidateFormFields(IFormCollection form, HashSet<string> allowed, out string? error)
    {
        error = null;
        foreach (var key in form.Keys)
        {
            if (!allowed.Contains(key))
            {
                error = $"Unknown form field '{key}'.";
                return false;
            }

            if (form[key].Count > 1)
            {
                error = $"Duplicate form field '{key}'.";
                return false;
            }
        }

        foreach (var group in form.Files.GroupBy(file => file.Name, StringComparer.Ordinal))
        {
            if (!allowed.Contains(group.Key))
            {
                error = $"Unknown form field '{group.Key}'.";
                return false;
            }

            if (group.Count() > 1)
            {
                error = $"Duplicate form field '{group.Key}'.";
                return false;
            }
        }

        return true;
    }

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

    private static Guid ReadOrCreateCorrelationId(HttpRequest request)
    {
        if (request.Headers.TryGetValue("X-Correlation-Id", out var values) &&
            Guid.TryParse(values.FirstOrDefault(), out var correlationId) &&
            correlationId != Guid.Empty)
        {
            return correlationId;
        }

        return Guid.NewGuid();
    }

    private static string SanitizeDownloadName(string fileName)
    {
        var candidate = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return "download";
        }

        Span<char> buffer = candidate.Length <= 256 ? stackalloc char[candidate.Length] : new char[candidate.Length];
        var written = 0;
        foreach (var ch in candidate)
        {
            if (char.IsControl(ch) || ch is '"' or '\\' or '/')
            {
                continue;
            }

            buffer[written++] = ch;
        }

        var cleaned = buffer[..written].Trim().TrimEnd('.').ToString();
        return string.IsNullOrWhiteSpace(cleaned) ? "download" : cleaned;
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
