using A.Square.PublicApi.Modules.Submissions.Application;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;



namespace A.Square.PublicApi.Modules.Submissions.Api;



[ApiController]

[DisableFormValueModelBinding]

[Route("api/v1/career-opportunities/{slug}/applications")]

public sealed class CareerApplicationsController : ControllerBase

{

    private readonly ISubmissionReadiness _readiness;

    private readonly ISubmissionTransportSettings _transport;

    private readonly ISubmissionCleanupSettings _cleanup;

    private readonly ISubmissionPermitGate _permits;

    private readonly IClientPartitionHasher _partitionHasher;

    private readonly ITurnstileVerifier _turnstile;

    private readonly IApplicableOpportunityLookup _opportunityLookup;

    private readonly ICareerApplicationAcceptanceStore _store;

    private readonly ISubmissionTempSpoolFactory _spoolFactory;

    private readonly IAcceptCareerApplication _accept;



    public CareerApplicationsController(

        ISubmissionReadiness readiness,

        ISubmissionTransportSettings transport,

        ISubmissionCleanupSettings cleanup,

        ISubmissionPermitGate permits,

        IClientPartitionHasher partitionHasher,

        ITurnstileVerifier turnstile,

        IApplicableOpportunityLookup opportunityLookup,

        ICareerApplicationAcceptanceStore store,

        ISubmissionTempSpoolFactory spoolFactory,

        IAcceptCareerApplication accept)

    {

        _readiness = readiness;

        _transport = transport;

        _cleanup = cleanup;

        _permits = permits;

        _partitionHasher = partitionHasher;

        _turnstile = turnstile;

        _opportunityLookup = opportunityLookup;

        _store = store;

        _spoolFactory = spoolFactory;

        _accept = accept;

    }



    [HttpPost]

    [ProducesResponseType(typeof(SubmissionAcceptedDto), StatusCodes.Status201Created)]

    public async Task<IActionResult> PostAsync(string slug, CancellationToken cancellationToken)

    {

        Response.Headers.CacheControl = "no-store";

        SubmissionRequestGuard.ApplyRequestSizeLimit(HttpContext, _transport.CareerRequestLimitBytes);



        try

        {

            if (!SubmissionMultipartParser.TryValidateEnvelope(Request, _transport, out var boundary))

            {

                throw SubmissionException.Validation("The request media type is invalid.");

            }



            var idempotencyKey = SubmissionRequestGuard.ReadIdempotencyKey(Request);

            var turnstileToken = SubmissionRequestGuard.ReadTurnstileToken(Request);



            if (!_readiness.CareerApplicationsAreEffectivelyEnabled)

            {

                throw SubmissionException.SurfaceDisabled();

            }



            var permit = await _permits.AcquireAsync(

                SubmissionRouteKind.CareerApplication,

                SubmissionRequestGuard.PartitionKey(HttpContext, _partitionHasher),

                cancellationToken);

            using (permit.Lease)

            {

                if (!permit.Acquired)

                {

                    throw SubmissionException.RateLimited(permit.RetryAfterSeconds);

                }



                await _turnstile.VerifyAsync(

                    turnstileToken,

                    TurnstileActions.CareerApplication,

                    cancellationToken);



                var known = await _store.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);

                var opportunity = await _opportunityLookup.FindAsync(slug, cancellationToken);

                if (opportunity is null && known is null)

                {

                    throw SubmissionException.OpportunityClosed();

                }



                await using var spool = _spoolFactory.Create(SubmissionRouteKind.CareerApplication);

                using var multipartCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

                multipartCts.CancelAfter(_cleanup.MultipartBodyTimeout);

                var body = await SubmissionMultipartParser.ReadAsync(

                    Request,

                    boundary,

                    spool,

                    _transport,

                    SubmissionFieldNames.CareerScalarFields,

                    SubmissionFieldNames.CareerFileFields,

                    allowRepeatedFiles: false,

                    SubmissionLimits.MaxCareerCvBytes,

                    multipartCts.Token);



                if (body.Files.Count != 1 || body.Files[0].FieldName != SubmissionFieldNames.Cv)

                {

                    throw SubmissionException.Validation("Exactly one CV is required.");

                }



                using var inspectionCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

                inspectionCts.CancelAfter(_cleanup.FileInspectionTimeout);

                var inspected = await UploadedFileInspector.InspectCareerCvAsync(

                    body.Files[0].LocalPath,

                    body.Files[0].FileName,

                    body.Files[0].DeclaredContentType,

                    inspectionCts.Token);



                var accepted = await _accept.ExecuteAsync(

                    new CareerApplicationAcceptanceCommand

                    {

                        IdempotencyKey = idempotencyKey,

                        OpportunitySlug = slug,

                        ScalarFields = body.Scalars,

                        Cv = inspected,

                        CorrelationId = HttpContext.TraceIdentifier,

                    },

                    cancellationToken);



                return StatusCode(StatusCodes.Status201Created, accepted);

            }

        }

        catch (OperationCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested)

        {

            return SubmissionProblem.From(HttpContext, SubmissionException.DependencyUnavailable());

        }

        catch (SubmissionException exception)

        {

            return SubmissionProblem.From(HttpContext, exception);

        }

    }

}
