using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.Profiles.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Profiles.Api;

public static class ProfilesModuleExtensions
{
    public static IServiceCollection AddProfilesModule(this IServiceCollection services) =>
        services.AddProfilesInfrastructure();

    public static IEndpointRouteBuilder MapProfilesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/profiles").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);

        group.MapGet(string.Empty, ListProfilesAsync);
        group.MapGet("/me", GetMeAsync);
        group.MapGet("/{employeeId:guid}", GetByIdAsync);
        group.MapPatch("/me", PatchMeAsync);
        group.MapPatch("/{employeeId:guid}", PatchByIdAsync);

        return app;
    }

    private static async Task<IResult> ListProfilesAsync(
        int? page,
        int? pageSize,
        Guid? departmentId,
        string? search,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProfileDirectoryService directory,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var effectivePage = page ?? 1;
        var effectivePageSize = pageSize ?? 25;
        if (effectivePage < 1 || effectivePageSize is < 1 or > 100)
        {
            return Results.BadRequest(new { detail = "page must be >= 1 and pageSize must be between 1 and 100." });
        }

        var normalizedSearch = ProfileFieldNormalization.CanonicalTrimToNull(search);
        if (normalizedSearch is not null &&
            ProfileFieldNormalization.UnicodeScalarCount(normalizedSearch) > 100)
        {
            return Results.BadRequest(new { detail = "search must not exceed 100 Unicode scalar values." });
        }

        var result = await directory.ListAsync(
            new ProfileListQuery(effectivePage, effectivePageSize, departmentId, normalizedSearch),
            cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetMeAsync(
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProfileDirectoryService directory,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var profile = await directory.GetActiveAsync(caller.Context!.EmployeeId, cancellationToken);
        return profile is null ? Results.NotFound() : Results.Ok(profile);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid employeeId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProfileDirectoryService directory,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var profile = await directory.GetActiveAsync(employeeId, cancellationToken);
        return profile is null ? Results.NotFound() : Results.Ok(profile);
    }

    private static async Task<IResult> PatchMeAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProfileUpdateService updates,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var mePatch = await ReadPatchAsync(request, cancellationToken);
        if (mePatch.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = mePatch.FailureDetail });
        }

        var result = await updates.UpdateSelfAsync(caller.Context!.EmployeeId, mePatch.Document!, cancellationToken);
        return MapUpdateResult(result);
    }

    private static async Task<IResult> PatchByIdAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProfileUpdateService updates,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var context = caller.Context!;
        if (context.EmployeeId == employeeId)
        {
            var selfPatch = await ReadPatchAsync(request, cancellationToken);
            if (selfPatch.FailureDetail is not null)
            {
                return Results.BadRequest(new { detail = selfPatch.FailureDetail });
            }

            return MapUpdateResult(await updates.UpdateSelfAsync(context.EmployeeId, selfPatch.Document!, cancellationToken));
        }

        if (!ProfileAuthorization.IsCeo(context))
        {
            // Authorize before target load; persist Denied with opaque supplied route UUID.
            await updates.RecordUnauthorizedCrossEditAsync(context.EmployeeId, employeeId, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var ceoPatch = await ReadPatchAsync(request, cancellationToken);
        if (ceoPatch.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = ceoPatch.FailureDetail });
        }

        var result = await updates.UpdateAsCeoAsync(context.EmployeeId, employeeId, ceoPatch.Document!, cancellationToken);
        return MapUpdateResult(result);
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

    private static async Task<PatchReadResult> ReadPatchAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return new PatchReadResult(null, "PATCH body must be valid JSON.");
        }

        using (document)
        {
            if (!ProfilePatchJsonParser.TryParse(document.RootElement, out var patch, out var parseError))
            {
                return new PatchReadResult(null, parseError);
            }

            return new PatchReadResult(patch, null);
        }
    }

    private static IResult MapUpdateResult(ProfileUpdateResult result) =>
        result switch
        {
            ProfileUpdateResult.Success success => Results.Ok(success.Profile),
            ProfileUpdateResult.NoOp noOp => Results.Ok(noOp.Profile),
            ProfileUpdateResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            ProfileUpdateResult.NotFound => Results.NotFound(),
            ProfileUpdateResult.ConcurrencyConflict => Results.Conflict(new { detail = "The profile was modified by another request." }),
            ProfileUpdateResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private sealed record CallerResolution(CurrentEmployeeAuthorizationContext? Context, IResult? Failure);

    private sealed record PatchReadResult(ProfilePatchDocument? Document, string? FailureDetail);
}
