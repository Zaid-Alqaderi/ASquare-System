using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.VendorDirectory.Api;

public static class VendorDirectoryModuleExtensions
{
    public static IServiceCollection AddVendorDirectoryModule(this IServiceCollection services) =>
        services.AddVendorDirectoryInfrastructure();

    public static IEndpointRouteBuilder MapVendorDirectoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/vendors").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
        group.MapGet(string.Empty, ListAsync);
        group.MapGet("/capabilities", GetCapabilitiesAsync);
        group.MapGet("/{vendorId:guid}", GetByIdAsync);
        group.MapPost(string.Empty, CreateAsync);
        group.MapPut("/{vendorId:guid}", UpdateAsync);
        group.MapPost("/{vendorId:guid}/archive", ArchiveAsync);
        group.MapPost("/{vendorId:guid}/restore", RestoreAsync);
        return app;
    }

    private static async Task<IResult> ListAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IVendorDirectoryQueryService queries,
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
        return result is null
            ? Results.StatusCode(StatusCodes.Status403Forbidden)
            : Results.Ok(result);
    }

    // UI gating only; every operation re-checks. Always 200 so it discloses nothing beyond the caller's own access.
    private static async Task<IResult> GetCapabilitiesAsync(
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        CancellationToken cancellationToken)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        if (!identity.IsAuthenticated)
        {
            return Results.Unauthorized();
        }

        var context = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (context is null ||
            !string.Equals(context.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return Results.Ok(new VendorCapabilitiesDto([]));
        }

        return Results.Ok(new VendorCapabilitiesDto(
            VendorDirectoryAuthorization.GetDepartmentCapabilities(context)));
    }

    private static async Task<IResult> GetByIdAsync(
        Guid vendorId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IVendorDirectoryQueryService queries,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.GetByIdAsync(caller.Context!, vendorId, cancellationToken);
        return result switch
        {
            VendorGetResult.Success success => Results.Ok(success.Vendor),
            _ => Results.NotFound(),
        };
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IVendorDirectoryCommandService commands,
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

        if (!VendorDirectoryBodyJsonParser.TryParseCreate(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.CreateAsync(caller.Context!, document, cancellationToken);
        return result switch
        {
            VendorCreateResult.Success success => Results.Created(
                $"/api/v1/vendors/{success.Vendor.Id}",
                success.Vendor),
            VendorCreateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            VendorCreateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> UpdateAsync(
        Guid vendorId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IVendorDirectoryCommandService commands,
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

        if (!VendorDirectoryBodyJsonParser.TryParseUpdate(json.Document!.RootElement, out var document, out var parseError) ||
            document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.UpdateAsync(caller.Context!, vendorId, document, cancellationToken);
        return MapUpdateResult(result);
    }

    private static Task<IResult> ArchiveAsync(
        Guid vendorId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IVendorDirectoryCommandService commands,
        CancellationToken cancellationToken) =>
        MutateLifecycleAsync(
            vendorId,
            request,
            identityAccessor,
            employeeResolver,
            commands.ArchiveAsync,
            cancellationToken);

    private static Task<IResult> RestoreAsync(
        Guid vendorId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IVendorDirectoryCommandService commands,
        CancellationToken cancellationToken) =>
        MutateLifecycleAsync(
            vendorId,
            request,
            identityAccessor,
            employeeResolver,
            commands.RestoreAsync,
            cancellationToken);

    private static async Task<IResult> MutateLifecycleAsync(
        Guid vendorId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        Func<CurrentEmployeeAuthorizationContext, Guid, Guid, CancellationToken, Task<VendorLifecycleResult>> action,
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

        if (!VendorDirectoryBodyJsonParser.TryParseLifecycle(json.Document!.RootElement, out var rowVersion, out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await action(caller.Context!, vendorId, rowVersion, cancellationToken);
        return MapLifecycleResult(result);
    }

    private static bool TryParseListQuery(HttpRequest request, out VendorListQuery query, out string error)
    {
        query = new VendorListQuery(Guid.Empty, 1, VendorDirectoryFieldNormalization.DefaultPageSize, false);
        error = string.Empty;

        if (!TryReadSingle(request, "departmentId", out var departmentIdRaw, out error) ||
            !TryReadSingle(request, "page", out var pageRaw, out error) ||
            !TryReadSingle(request, "pageSize", out var pageSizeRaw, out error) ||
            !TryReadSingle(request, "includeArchived", out var includeArchivedRaw, out error))
        {
            return false;
        }

        if (string.IsNullOrEmpty(departmentIdRaw) ||
            !Guid.TryParse(departmentIdRaw, out var departmentId) ||
            !VendorDirectoryAuthorization.IsManagedDepartment(departmentId))
        {
            error = "departmentId must be a recognized vendor directory department.";
            return false;
        }

        if (!TryParsePositiveInt(pageRaw, defaultValue: 1, min: 1, max: int.MaxValue, "page", out var page, out error) ||
            !TryParsePositiveInt(
                pageSizeRaw,
                defaultValue: VendorDirectoryFieldNormalization.DefaultPageSize,
                min: 1,
                max: VendorDirectoryFieldNormalization.MaxPageSize,
                "pageSize",
                out var pageSize,
                out error))
        {
            return false;
        }

        var includeArchived = false;
        if (includeArchivedRaw is not null)
        {
            if (!bool.TryParse(includeArchivedRaw, out includeArchived))
            {
                error = "includeArchived must be a boolean.";
                return false;
            }
        }

        if (!VendorDirectoryFieldNormalization.TryGetSkipOffset(page, pageSize, out _, out error))
        {
            return false;
        }

        query = new VendorListQuery(departmentId, page, pageSize, includeArchived);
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

    private static IResult MapUpdateResult(VendorUpdateResult result) =>
        result switch
        {
            VendorUpdateResult.Success success => Results.Ok(success.Vendor),
            VendorUpdateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            VendorUpdateResult.NotFound => Results.NotFound(),
            VendorUpdateResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The vendor was modified by another request." }),
            VendorUpdateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private static IResult MapLifecycleResult(VendorLifecycleResult result) =>
        result switch
        {
            VendorLifecycleResult.Success success => Results.Ok(success.Vendor),
            VendorLifecycleResult.NoOp noOp => Results.Ok(noOp.Vendor),
            VendorLifecycleResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            VendorLifecycleResult.NotFound => Results.NotFound(),
            VendorLifecycleResult.ConcurrencyConflict => Results.Conflict(
                new { detail = "The vendor was modified by another request." }),
            VendorLifecycleResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private sealed record CallerResolution(CurrentEmployeeAuthorizationContext? Context, IResult? Failure);

    private sealed record JsonReadResult(JsonDocument? Document, string? FailureDetail);
}
