using System.Linq;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.Profiles.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Profiles.Api;

public static class ProfilesModuleExtensions
{
    private const int MultipartOverheadBytes = 64 * 1024;

    public static IServiceCollection AddProfilesModule(this IServiceCollection services) =>
        services.AddProfilesInfrastructure();

    public static IEndpointRouteBuilder MapProfilesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/profiles").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);

        group.MapGet(string.Empty, ListProfilesAsync);
        group.MapGet("/me", GetMeAsync);
        group.MapGet("/me/activity", GetMyActivityAsync);
        // Any authenticated employee may look up a colleague's public-safe profile by username (still requires
        // login — see AuthenticatedInternalUser above). Distinct from GetByIdAsync, which returns the richer
        // ProfileDetailDto (WorkEmail/WorkPhone included) used by self/cross-edit flows.
        group.MapGet("/by-username/{username}", GetByUsernameAsync);
        group.MapGet("/{employeeId:guid}", GetByIdAsync);
        group.MapPatch("/me", PatchMeAsync);
        group.MapPatch("/{employeeId:guid}", PatchByIdAsync);

        // Avatars are self-service only: a person changes their own, everyone signed in may read any.
        group.MapGet("/me/avatar", GetMyAvatarAsync);
        group.MapGet("/{employeeId:guid}/avatar", GetAvatarByIdAsync);
        group.MapPatch("/me/avatar", PatchMyAvatarAsync)
            .WithMetadata(new RequestSizeLimitAttribute(ProfileAvatarPolicy.MaxBytes + MultipartOverheadBytes));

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
        var redacted = result with { Items = result.Items.Select(item => RedactContactInfo(item, caller.Context!)).ToArray() };
        return Results.Ok(redacted);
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

    private static async Task<IResult> GetMyActivityAsync(
        int? page,
        int? pageSize,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProfileActivityService activity,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var effectivePage = page ?? 1;
        var effectivePageSize = pageSize ?? ProfileActivityPaging.DefaultPageSize;
        if (effectivePage < 1 || effectivePageSize is < 1 or > ProfileActivityPaging.MaxPageSize)
        {
            return Results.BadRequest(new
            {
                detail = $"page must be >= 1 and pageSize must be between 1 and {ProfileActivityPaging.MaxPageSize}.",
            });
        }

        // Always the caller's own feed: there is no employee id in the route to widen it.
        return Results.Ok(await activity.ListForEmployeeAsync(
            caller.Context!.EmployeeId,
            effectivePage,
            effectivePageSize,
            cancellationToken));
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
        return profile is null ? Results.NotFound() : Results.Ok(RedactContactInfo(profile, caller.Context!));
    }

    private static async Task<IResult> GetByUsernameAsync(
        string username,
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

        var profile = await directory.GetPublicByUsernameAsync(username, cancellationToken);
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

        if (!ProfileAuthorization.CanEditProfile(context, employeeId))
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

    private static async Task<IResult> GetMyAvatarAsync(
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProfileAvatarStore avatars,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        return await AvatarResultAsync(caller.Context!.EmployeeId, avatars, response, cancellationToken);
    }

    private static async Task<IResult> GetAvatarByIdAsync(
        Guid employeeId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProfileDirectoryService directory,
        IProfileAvatarStore avatars,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        // Active employees can have an avatar even before an employee_profiles row exists (avatar store is keyed by id).
        if (!await directory.IsActiveEmployeeAsync(employeeId, cancellationToken))
        {
            return Results.NotFound();
        }

        return await AvatarResultAsync(employeeId, avatars, response, cancellationToken);
    }

    private static async Task<IResult> AvatarResultAsync(
        Guid employeeId,
        IProfileAvatarStore avatars,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var avatar = await avatars.OpenAsync(employeeId, cancellationToken);
        if (avatar is null)
        {
            return Results.NotFound();
        }

        // The image is replaced in place at the same address, so it must be revalidated (ETag / Last-Modified) on use.
        response.Headers.CacheControl = "private, no-cache";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        var etag = new EntityTagHeaderValue($"\"{avatar.LastModified.UtcTicks:x}-{avatar.Length:x}\"");
        return Results.File(avatar.Content, avatar.ContentType, lastModified: avatar.LastModified, entityTag: etag);
    }

    private static async Task<IResult> PatchMyAvatarAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IProfileAvatarStore avatars,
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
        if (form.Count > 0 || form.Files.Count != 1 || form.Files.GetFile("file") is not { } file)
        {
            return Results.BadRequest(new { detail = "The form must contain exactly one file field named 'file'." });
        }

        await using var stream = file.OpenReadStream();
        var result = await avatars.SaveAsync(caller.Context!.EmployeeId, stream, cancellationToken);
        return result switch
        {
            ProfileAvatarSaveResult.Success => Results.NoContent(),
            ProfileAvatarSaveResult.TooLarge => Results.StatusCode(StatusCodes.Status413PayloadTooLarge),
            ProfileAvatarSaveResult.Invalid invalid => Results.BadRequest(new { detail = invalid.Detail }),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static ProfileListItemDto RedactContactInfo(ProfileListItemDto item, CurrentEmployeeAuthorizationContext caller) =>
        ProfileAuthorization.CanViewContactInfo(caller, item.EmployeeId, item.Department?.Id)
            ? item
            : item with { WorkEmail = null, WorkPhone = null };

    private static ProfileDetailDto RedactContactInfo(ProfileDetailDto profile, CurrentEmployeeAuthorizationContext caller) =>
        ProfileAuthorization.CanViewContactInfo(caller, profile.EmployeeId, profile.Department?.Id)
            ? profile
            : profile with { WorkEmail = null, WorkPhone = null };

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
