using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.Organization.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace A.Square.InternalSystem.EmploymentPortal.Api;

/// <summary>
/// D-042 committee management. Reads: active CEO or <c>Employees.View</c>. Every mutation: active CEO only, with a
/// privacy-safe Employment Portal denial audit otherwise. Writes go through Organization-owned contracts.
/// </summary>
public static partial class EmploymentPortalModuleExtensions
{
    private static void MapCommitteeEndpoints(RouteGroupBuilder group)
    {
        group.MapGet("/permissions", ListPermissionsAsync);
        group.MapGet("/committees", ListCommitteesAsync);
        group.MapGet("/committees/{committeeId:guid}", GetCommitteeAsync);
        group.MapPost("/committees", CreateCommitteeAsync);
        group.MapMethods("/committees/{committeeId:guid}", ["PATCH"], UpdateCommitteeAsync);
        group.MapPost("/committees/{committeeId:guid}/deactivate", DeactivateCommitteeAsync);
        group.MapPost("/committees/{committeeId:guid}/reactivate", ReactivateCommitteeAsync);
        group.MapDelete("/committees/{committeeId:guid}", DeleteCommitteeAsync);
        group.MapPut("/committees/{committeeId:guid}/permissions", SetCommitteePermissionsAsync);
        group.MapPost("/committees/{committeeId:guid}/members", AddCommitteeMemberAsync);
        group.MapPost("/committees/{committeeId:guid}/members/{membershipId:guid}/revoke", RevokeCommitteeMemberAsync);
        group.MapPut("/committees/{committeeId:guid}/members/{membershipId:guid}/permissions", SetMemberPermissionsAsync);
        group.MapGet("/employees/{employeeId:guid}/permissions", GetEmployeePermissionsAsync);
    }

    private static Task<IResult> GetEmployeePermissionsAsync(
        Guid employeeId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupQueryService committees,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        ReadCommitteesAsync(
            identityAccessor,
            employeeResolver,
            commands,
            async () => await committees.GetEmployeePermissionsAsync(employeeId, cancellationToken) is { } breakdown
                ? Results.Ok(breakdown)
                : Results.NotFound(),
            cancellationToken);

    private static Task<IResult> ListPermissionsAsync(
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupQueryService committees,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        ReadCommitteesAsync(
            identityAccessor,
            employeeResolver,
            commands,
            async () => Results.Ok(await committees.ListPermissionsAsync(cancellationToken)),
            cancellationToken);

    private static Task<IResult> ListCommitteesAsync(
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupQueryService committees,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        ReadCommitteesAsync(
            identityAccessor,
            employeeResolver,
            commands,
            async () => Results.Ok(await committees.ListAsync(cancellationToken)),
            cancellationToken);

    private static Task<IResult> GetCommitteeAsync(
        Guid committeeId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupQueryService committees,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        ReadCommitteesAsync(
            identityAccessor,
            employeeResolver,
            commands,
            async () => await committees.GetAsync(committeeId, cancellationToken) is { } detail
                ? Results.Ok(detail)
                : Results.NotFound(),
            cancellationToken);

    private static Task<IResult> CreateCommitteeAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupCommandService committeeCommands,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateCommitteeAsync(
            request,
            identityAccessor,
            employeeResolver,
            commands,
            async (caller, correlationId, json) =>
                EmploymentPortalCommitteeBodyJsonParser.TryParseCreate(json, out var command, out var error)
                    ? MapCommitteeResult(await committeeCommands.CreateAsync(caller, command!, correlationId, cancellationToken))
                    : Results.BadRequest(new { detail = error }),
            cancellationToken);

    private static Task<IResult> UpdateCommitteeAsync(
        Guid committeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupCommandService committeeCommands,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateCommitteeAsync(
            request,
            identityAccessor,
            employeeResolver,
            commands,
            async (caller, correlationId, json) =>
                EmploymentPortalCommitteeBodyJsonParser.TryParseUpdate(json, out var command, out var error)
                    ? MapCommitteeResult(await committeeCommands.UpdateAsync(
                        caller,
                        committeeId,
                        command!,
                        correlationId,
                        cancellationToken))
                    : Results.BadRequest(new { detail = error }),
            cancellationToken);

    private static Task<IResult> DeactivateCommitteeAsync(
        Guid committeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupCommandService committeeCommands,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        SetCommitteeActiveAsync(
            committeeId,
            isActive: false,
            request,
            identityAccessor,
            employeeResolver,
            committeeCommands,
            commands,
            cancellationToken);

    private static Task<IResult> ReactivateCommitteeAsync(
        Guid committeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupCommandService committeeCommands,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        SetCommitteeActiveAsync(
            committeeId,
            isActive: true,
            request,
            identityAccessor,
            employeeResolver,
            committeeCommands,
            commands,
            cancellationToken);

    private static Task<IResult> DeleteCommitteeAsync(
        Guid committeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupCommandService committeeCommands,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateCommitteeAsync(
            request,
            identityAccessor,
            employeeResolver,
            commands,
            async (caller, correlationId, json) =>
                EmploymentPortalCommitteeBodyJsonParser.TryParseRowVersionOnly(json, out var rowVersion, out var error)
                    ? MapCommitteeResult(await committeeCommands.DeleteAsync(
                        caller,
                        committeeId,
                        rowVersion,
                        correlationId,
                        cancellationToken))
                    : Results.BadRequest(new { detail = error }),
            cancellationToken);

    private static Task<IResult> SetCommitteeActiveAsync(
        Guid committeeId,
        bool isActive,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupCommandService committeeCommands,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateCommitteeAsync(
            request,
            identityAccessor,
            employeeResolver,
            commands,
            async (caller, correlationId, json) =>
                EmploymentPortalCommitteeBodyJsonParser.TryParseRowVersionOnly(json, out var rowVersion, out var error)
                    ? MapCommitteeResult(await committeeCommands.SetActiveAsync(
                        caller,
                        committeeId,
                        rowVersion,
                        isActive,
                        correlationId,
                        cancellationToken))
                    : Results.BadRequest(new { detail = error }),
            cancellationToken);

    private static Task<IResult> SetCommitteePermissionsAsync(
        Guid committeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupCommandService committeeCommands,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateCommitteeAsync(
            request,
            identityAccessor,
            employeeResolver,
            commands,
            async (caller, correlationId, json) =>
                EmploymentPortalCommitteeBodyJsonParser.TryParsePermissions(json, out var command, out var error)
                    ? MapCommitteeResult(await committeeCommands.SetPermissionsAsync(
                        caller,
                        committeeId,
                        command!,
                        correlationId,
                        cancellationToken))
                    : Results.BadRequest(new { detail = error }),
            cancellationToken);

    private static Task<IResult> SetMemberPermissionsAsync(
        Guid committeeId,
        Guid membershipId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupCommandService committeeCommands,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateCommitteeAsync(
            request,
            identityAccessor,
            employeeResolver,
            commands,
            async (caller, correlationId, json) =>
                EmploymentPortalCommitteeBodyJsonParser.TryParsePermissions(json, out var command, out var error)
                    ? MapCommitteeResult(await committeeCommands.SetMemberPermissionsAsync(
                        caller,
                        committeeId,
                        membershipId,
                        command!,
                        correlationId,
                        cancellationToken))
                    : Results.BadRequest(new { detail = error }),
            cancellationToken);

    private static Task<IResult> AddCommitteeMemberAsync(
        Guid committeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupQueryService committees,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateCommitteeAsync(
            request,
            identityAccessor,
            employeeResolver,
            commands,
            async (caller, correlationId, json) =>
            {
                if (!EmploymentPortalCommitteeBodyJsonParser.TryParseMemberAdd(json, out var employeeId, out var reason, out var error))
                {
                    return Results.BadRequest(new { detail = error });
                }

                if (await committees.GetAsync(committeeId, cancellationToken) is null)
                {
                    return Results.NotFound();
                }

                if (await queries.GetByIdAsync(caller, employeeId, cancellationToken)
                    is not EmploymentPortalGetResult.Success employee)
                {
                    return Results.UnprocessableEntity(new { detail = "The employee does not exist." });
                }

                var result = await commands.AssignCommitteeMembershipAsync(
                    caller,
                    employeeId,
                    new EmploymentPortalCommitteeAssignDocument(employee.Employee.RowVersion, committeeId, reason),
                    correlationId,
                    cancellationToken);
                return await MapMembershipResultAsync(result, committees, committeeId, cancellationToken);
            },
            cancellationToken);

    private static Task<IResult> RevokeCommitteeMemberAsync(
        Guid committeeId,
        Guid membershipId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IOrganizationalGroupQueryService committees,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateCommitteeAsync(
            request,
            identityAccessor,
            employeeResolver,
            commands,
            async (caller, correlationId, json) =>
            {
                if (!EmploymentPortalCommitteeBodyJsonParser.TryParseMemberRevoke(json, out var reason, out var error))
                {
                    return Results.BadRequest(new { detail = error });
                }

                if (await committees.FindMemberEmployeeIdAsync(committeeId, membershipId, cancellationToken)
                    is not Guid employeeId)
                {
                    return Results.NotFound();
                }

                if (await queries.GetByIdAsync(caller, employeeId, cancellationToken)
                    is not EmploymentPortalGetResult.Success employee)
                {
                    return Results.NotFound();
                }

                var result = await commands.RevokeCommitteeMembershipAsync(
                    caller,
                    employeeId,
                    membershipId,
                    new EmploymentPortalLifecycleDocument(employee.Employee.RowVersion, reason),
                    correlationId,
                    cancellationToken);
                return await MapMembershipResultAsync(result, committees, committeeId, cancellationToken);
            },
            cancellationToken);

    private static async Task<IResult> ReadCommitteesAsync(
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalCommandService commands,
        Func<Task<IResult>> read,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!EmploymentPortalAuthorization.CanView(caller.Context!))
        {
            await commands.AppendAccessDeniedAsync(caller.Context!, resourceEmployeeId: null, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        return await read();
    }

    private static async Task<IResult> MutateCommitteeAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalCommandService commands,
        Func<CurrentEmployeeAuthorizationContext, Guid, JsonElement, Task<IResult>> execute,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!EmploymentPortalAuthorization.IsActiveCeo(caller.Context!))
        {
            await commands.AppendAccessDeniedAsync(caller.Context!, resourceEmployeeId: null, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!TryReadRequiredUuidHeader(request, CorrelationHeader, out var correlationId, out var headerError))
        {
            return Results.BadRequest(new { detail = headerError });
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        using var document = json.Document!;
        return await execute(caller.Context!, correlationId, document.RootElement);
    }

    private static IResult MapCommitteeResult(CommitteeMutationResult result) =>
        result switch
        {
            CommitteeMutationResult.Created created => Results.Created(
                $"/api/v1/employment/committees/{created.Committee.Id}",
                created.Committee),
            CommitteeMutationResult.Success success => Results.Ok(success.Committee),
            CommitteeMutationResult.Deleted => Results.NoContent(),
            CommitteeMutationResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            CommitteeMutationResult.NotFound => Results.NotFound(),
            CommitteeMutationResult.Conflict conflict => Results.Conflict(new { detail = conflict.Detail }),
            CommitteeMutationResult.Invalid invalid => Results.UnprocessableEntity(new { detail = invalid.Detail }),
            CommitteeMutationResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private static async Task<IResult> MapMembershipResultAsync(
        EmploymentPortalMutationResult result,
        IOrganizationalGroupQueryService committees,
        Guid committeeId,
        CancellationToken cancellationToken)
    {
        if (result is not EmploymentPortalMutationResult.Success)
        {
            return MapMutationResult(result);
        }

        return await committees.GetAsync(committeeId, cancellationToken) is { } detail
            ? Results.Ok(detail)
            : Results.NotFound();
    }
}
