using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.EmploymentPortal.Api;

public static partial class EmploymentPortalModuleExtensions
{
    private const string CorrelationHeader = "X-Correlation-Id";
    private const string OperationHeader = "X-Operation-Id";

    /// <summary>Set on a successful hire: <c>Sent</c> or <c>NotSent</c> (retry via the activation resend route).</summary>
    public const string ActivationEmailHeader = "X-Activation-Email";

    public static IServiceCollection AddEmploymentPortalModule(this IServiceCollection services) =>
        services.AddEmploymentPortalInfrastructure();

    public static IEndpointRouteBuilder MapEmploymentPortalEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/employment").RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
        group.MapGet("/employees", ListAsync);
        group.MapGet("/employees/{employeeId:guid}", GetByIdAsync);
        group.MapPost("/employees", CreateAsync);
        group.MapMethods("/employees/{employeeId:guid}", ["PATCH"], PatchAsync);
        group.MapPost("/employees/{employeeId:guid}/activate", ActivateAsync);
        group.MapPost("/employees/{employeeId:guid}/activation", ResendActivationAsync);
        group.MapPost("/employees/{employeeId:guid}/deactivate", DeactivateAsync);
        group.MapPost("/employees/{employeeId:guid}/reactivate", ReactivateAsync);
        group.MapPost("/employees/{employeeId:guid}/promote", PromoteAsync);
        group.MapPost("/employees/{employeeId:guid}/transfer", TransferAsync);
        group.MapPost("/employees/{employeeId:guid}/department/revoke", RevokeDepartmentAsync);
        group.MapPost("/employees/{employeeId:guid}/roles", AssignRoleAsync);
        group.MapPost("/employees/{employeeId:guid}/roles/{roleCode}/revoke", RevokeRoleAsync);
        group.MapPost("/employees/{employeeId:guid}/committee-memberships", AssignCommitteeAsync);
        group.MapPost("/employees/{employeeId:guid}/committee-memberships/{membershipId:guid}/revoke", RevokeCommitteeAsync);
        group.MapPost("/employees/{employeeId:guid}/strikes", AddStrikeAsync);
        group.MapPost("/employees/{employeeId:guid}/strikes/{strikeId:guid}/revoke", RemoveStrikeAsync);
        group.MapPost("/ceo/handover", HandoverCeoAsync);
        MapCommitteeEndpoints(group);
        return app;
    }

    private static async Task<IResult> ListAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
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

        if (!TryParseListQuery(request, out var listQuery, out var parseError))
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await queries.ListAsync(caller.Context!, listQuery, cancellationToken);
        return result is null
            ? Results.StatusCode(StatusCodes.Status403Forbidden)
            : Results.Ok(result);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid employeeId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!EmploymentPortalAuthorization.CanView(caller.Context!))
        {
            await commands.AppendAccessDeniedAsync(caller.Context!, employeeId, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var result = await queries.GetByIdAsync(caller.Context!, employeeId, cancellationToken);
        return result switch
        {
            EmploymentPortalGetResult.Success success => Results.Ok(success.Employee),
            EmploymentPortalGetResult.NotFound => Results.NotFound(),
            EmploymentPortalGetResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalCommandService commands,
        IEmploymentPortalActivationDispatcher activation,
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

        if (!TryReadRequiredUuidHeader(request, CorrelationHeader, out var correlationId, out var headerError)
            || !TryReadRequiredUuidHeader(request, OperationHeader, out var operationId, out headerError))
        {
            return Results.BadRequest(new { detail = headerError });
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        if (!EmploymentPortalBodyJsonParser.TryParseCreate(json.Document!.RootElement, out var document, out var parseError)
            || document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        var result = await commands.CreateAsync(caller.Context!, document, correlationId, operationId, cancellationToken);
        if (result is EmploymentPortalMutationResult.Created created)
        {
            // The hire is committed; a delivery problem must not turn it into an error. The CEO can resend.
            var sent = await activation.SendAsync(created.Employee.Id, cancellationToken);
            request.HttpContext.Response.Headers[ActivationEmailHeader] =
                sent.Outcome == EmploymentPortalActivationOutcome.Sent ? "Sent" : "NotSent";
        }

        return MapMutationResult(result, createdLocationFactory: detail => $"/api/v1/employment/employees/{detail.Id}");
    }

    private static async Task<IResult> ResendActivationAsync(
        Guid employeeId,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        IEmploymentPortalActivationDispatcher activation,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!EmploymentPortalAuthorization.IsActiveCeo(caller.Context!))
        {
            await commands.AppendAccessDeniedAsync(caller.Context!, employeeId, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var existing = await queries.GetByIdAsync(caller.Context!, employeeId, cancellationToken);
        if (existing is EmploymentPortalGetResult.NotFound)
        {
            return Results.NotFound();
        }

        if (existing is EmploymentPortalGetResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var sent = await activation.SendAsync(employeeId, cancellationToken);
        return sent.Outcome switch
        {
            EmploymentPortalActivationOutcome.Sent => Results.Accepted(value: new { activationEmail = "Sent" }),
            EmploymentPortalActivationOutcome.NotFound => Results.NotFound(),
            EmploymentPortalActivationOutcome.Rejected => Results.Conflict(new { detail = sent.Detail }),
            _ => Results.Json(new { detail = sent.Detail }, statusCode: StatusCodes.Status502BadGateway),
        };
    }

    private static Task<IResult> PatchAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParsePatch(json, out var document, out var parseError) || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.PatchAsync(caller, employeeId, document, correlationId, cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> ActivateAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetLifecycleAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            (caller, document, correlationId, operationId) =>
                commands.ActivateAsync(caller, employeeId, document, correlationId, operationId, cancellationToken),
            cancellationToken);

    private static Task<IResult> DeactivateAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetLifecycleAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            (caller, document, correlationId, operationId) =>
                commands.DeactivateAsync(caller, employeeId, document, correlationId, operationId, cancellationToken),
            cancellationToken);

    private static Task<IResult> ReactivateAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: true,
            async (caller, correlationId, operationId, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseReactivate(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.ReactivateAsync(
                        caller,
                        employeeId,
                        document,
                        correlationId,
                        operationId!.Value,
                        cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> PromoteAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParsePromote(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.PromoteAsync(caller, employeeId, document, correlationId, cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> TransferAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseTransfer(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.TransferAsync(caller, employeeId, document, correlationId, cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> RevokeDepartmentAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseLifecycle(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.RevokeDepartmentAsync(caller, employeeId, document, correlationId, cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> AssignRoleAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseAssignRole(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.AssignRoleAsync(caller, employeeId, document, correlationId, cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> RevokeRoleAsync(
        Guid employeeId,
        string roleCode,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseLifecycle(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.RevokeRoleAsync(
                        caller,
                        employeeId,
                        roleCode,
                        document,
                        correlationId,
                        cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> AssignCommitteeAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseCommitteeAssign(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.AssignCommitteeMembershipAsync(
                        caller,
                        employeeId,
                        document,
                        correlationId,
                        cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> RevokeCommitteeAsync(
        Guid employeeId,
        Guid membershipId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseLifecycle(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.RevokeCommitteeMembershipAsync(
                        caller,
                        employeeId,
                        membershipId,
                        document,
                        correlationId,
                        cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> AddStrikeAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseLifecycle(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.AddStrikeAsync(caller, employeeId, document, correlationId, cancellationToken));
            },
            cancellationToken);

    private static Task<IResult> RemoveStrikeAsync(
        Guid employeeId,
        Guid strikeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: false,
            async (caller, correlationId, _, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseLifecycle(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await commands.RemoveStrikeAsync(
                        caller,
                        employeeId,
                        strikeId,
                        document,
                        correlationId,
                        cancellationToken));
            },
            cancellationToken);

    private static async Task<IResult> HandoverCeoAsync(
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalCommandService commands,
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

        if (!EmploymentPortalBodyJsonParser.TryParseCeoHandover(json.Document!.RootElement, out var document, out var parseError)
            || document is null)
        {
            return Results.BadRequest(new { detail = parseError });
        }

        return MapMutationResult(
            await commands.HandoverCeoAsync(caller.Context!, document, correlationId, cancellationToken));
    }

    private static Task<IResult> MutateTargetLifecycleAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        Func<CurrentEmployeeAuthorizationContext, EmploymentPortalLifecycleDocument, Guid, Guid, Task<EmploymentPortalMutationResult>> action,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            employeeId,
            request,
            identityAccessor,
            employeeResolver,
            queries,
            commands,
            requireOperationId: true,
            async (caller, correlationId, operationId, json) =>
            {
                if (!EmploymentPortalBodyJsonParser.TryParseLifecycle(json, out var document, out var parseError)
                    || document is null)
                {
                    return Results.BadRequest(new { detail = parseError });
                }

                return MapMutationResult(
                    await action(caller, document, correlationId, operationId!.Value));
            },
            cancellationToken);

    private static async Task<IResult> MutateTargetAsync(
        Guid employeeId,
        HttpRequest request,
        IExternalRequestIdentityAccessor identityAccessor,
        ICurrentEmployeeContextResolver employeeResolver,
        IEmploymentPortalQueryService queries,
        IEmploymentPortalCommandService commands,
        bool requireOperationId,
        Func<CurrentEmployeeAuthorizationContext, Guid, Guid?, JsonElement, Task<IResult>> execute,
        CancellationToken cancellationToken)
    {
        var caller = await ResolveActiveCallerAsync(identityAccessor, employeeResolver, cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!EmploymentPortalAuthorization.IsActiveCeo(caller.Context!))
        {
            await commands.AppendAccessDeniedAsync(caller.Context!, employeeId, cancellationToken);
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var existing = await queries.GetByIdAsync(caller.Context!, employeeId, cancellationToken);
        if (existing is EmploymentPortalGetResult.NotFound)
        {
            return Results.NotFound();
        }

        if (existing is EmploymentPortalGetResult.Denied)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!TryReadRequiredUuidHeader(request, CorrelationHeader, out var correlationId, out var headerError))
        {
            return Results.BadRequest(new { detail = headerError });
        }

        Guid? operationId = null;
        if (requireOperationId)
        {
            if (!TryReadRequiredUuidHeader(request, OperationHeader, out var parsedOperationId, out headerError))
            {
                return Results.BadRequest(new { detail = headerError });
            }

            operationId = parsedOperationId;
        }

        var json = await ReadJsonAsync(request, cancellationToken);
        if (json.FailureDetail is not null)
        {
            return Results.BadRequest(new { detail = json.FailureDetail });
        }

        return await execute(caller.Context!, correlationId, operationId, json.Document!.RootElement);
    }

    private static IResult MapMutationResult(
        EmploymentPortalMutationResult result,
        Func<EmploymentPortalDetail, string>? createdLocationFactory = null) =>
        result switch
        {
            EmploymentPortalMutationResult.Created created => Results.Created(
                createdLocationFactory?.Invoke(created.Employee) ?? $"/api/v1/employment/employees/{created.Employee.Id}",
                created.Employee),
            EmploymentPortalMutationResult.Success success => Results.Ok(success.Employee),
            EmploymentPortalMutationResult.Denied => Results.StatusCode(StatusCodes.Status403Forbidden),
            EmploymentPortalMutationResult.NotFound => Results.NotFound(),
            EmploymentPortalMutationResult.Conflict conflict => Results.Conflict(new { detail = conflict.Detail }),
            EmploymentPortalMutationResult.Invalid invalid => Results.UnprocessableEntity(new { detail = invalid.Detail }),
            EmploymentPortalMutationResult.ValidationFailed failed => Results.BadRequest(new { detail = failed.Detail }),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
        };

    private static bool TryParseListQuery(HttpRequest request, out EmploymentPortalListQuery query, out string error)
    {
        query = new EmploymentPortalListQuery(1, EmploymentPortalFieldNormalization.DefaultPageSize, null, null, null, null);
        error = string.Empty;

        if (!TryReadSingle(request, "page", out var pageRaw, out error)
            || !TryReadSingle(request, "pageSize", out var pageSizeRaw, out error)
            || !TryReadSingle(request, "status", out var status, out error)
            || !TryReadSingle(request, "departmentId", out var departmentRaw, out error)
            || !TryReadSingle(request, "roleCode", out var roleCode, out error)
            || !TryReadSingle(request, "search", out var search, out error)
            || !TryParsePositiveInt(pageRaw, 1, 1, int.MaxValue, "page", out var page, out error)
            || !TryParsePositiveInt(
                pageSizeRaw,
                EmploymentPortalFieldNormalization.DefaultPageSize,
                1,
                EmploymentPortalFieldNormalization.MaxPageSize,
                "pageSize",
                out var pageSize,
                out error))
        {
            return false;
        }

        Guid? departmentId = null;
        if (departmentRaw is not null)
        {
            if (!Guid.TryParse(departmentRaw, out var parsed) || parsed == Guid.Empty)
            {
                error = "departmentId must be a nonempty UUID.";
                return false;
            }

            departmentId = parsed;
        }

        if (status is not null)
        {
            status = EmploymentPortalFieldNormalization.TrimCanonicalEdges(status);
            if (status.Length == 0)
            {
                error = "status is invalid.";
                return false;
            }
        }

        if (roleCode is not null)
        {
            if (!EmploymentPortalFieldNormalization.TryNormalizeRoleCode(roleCode, out var normalizedRole, out error))
            {
                return false;
            }

            roleCode = normalizedRole;
        }

        if (search is not null)
        {
            search = EmploymentPortalFieldNormalization.CanonicalTrimToNull(search);
            if (search is not null
                && (EmploymentPortalFieldNormalization.ContainsControlCharacter(search)
                    || EmploymentPortalFieldNormalization.UnicodeScalarCount(search)
                        > EmploymentPortalFieldNormalization.SearchMaxScalars))
            {
                error = "search is invalid.";
                return false;
            }
        }

        query = new EmploymentPortalListQuery(page, pageSize, status, departmentId, roleCode, search);
        return true;
    }

    private static bool TryReadRequiredUuidHeader(
        HttpRequest request,
        string headerName,
        out Guid value,
        out string error)
    {
        value = Guid.Empty;
        error = string.Empty;
        if (!request.Headers.TryGetValue(headerName, out var values) || values.Count == 0)
        {
            error = $"{headerName} is required.";
            return false;
        }

        if (values.Count != 1)
        {
            error = $"{headerName} must be supplied exactly once.";
            return false;
        }

        var raw = values[0];
        if (string.IsNullOrWhiteSpace(raw) || !Guid.TryParse(raw, out value) || value == Guid.Empty)
        {
            error = $"{headerName} must be a nonempty UUID.";
            return false;
        }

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

        if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out value)
            || value < min
            || value > max)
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
        if (context is null
            || !string.Equals(context.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            // D-015: anonymous / unresolved / inactive => 401
            return new CallerResolution(null, Results.Unauthorized());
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
