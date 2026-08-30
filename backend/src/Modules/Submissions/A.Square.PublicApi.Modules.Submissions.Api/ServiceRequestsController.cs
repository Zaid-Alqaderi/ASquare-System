using A.Square.PublicApi.Modules.Submissions.Application;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;



namespace A.Square.PublicApi.Modules.Submissions.Api;



[ApiController]

[DisableFormValueModelBinding]

[Route("api/v1/service-requests")]

public sealed class ServiceRequestsController : ControllerBase

{

    private readonly ISubmissionReadiness _readiness;

    private readonly ISubmissionTransportSettings _transport;

    private readonly ISubmissionCleanupSettings _cleanup;

    private readonly ISubmissionPermitGate _permits;

    private readonly IClientPartitionHasher _partitionHasher;

    private readonly ITurnstileVerifier _turnstile;

    private readonly IPublishedDepartmentServiceLookup _selectionLookup;

    private readonly IServiceRequestAcceptanceStore _store;

    private readonly ISubmissionTempSpoolFactory _spoolFactory;

    private readonly IAcceptServiceRequest _accept;



    public ServiceRequestsController(

        ISubmissionReadiness readiness,

        ISubmissionTransportSettings transport,

        ISubmissionCleanupSettings cleanup,

        ISubmissionPermitGate permits,

        IClientPartitionHasher partitionHasher,

        ITurnstileVerifier turnstile,

        IPublishedDepartmentServiceLookup selectionLookup,

        IServiceRequestAcceptanceStore store,

        ISubmissionTempSpoolFactory spoolFactory,

        IAcceptServiceRequest accept)

    {

        _readiness = readiness;

        _transport = transport;

        _cleanup = cleanup;

        _permits = permits;

        _partitionHasher = partitionHasher;

        _turnstile = turnstile;

        _selectionLookup = selectionLookup;

        _store = store;

        _spoolFactory = spoolFactory;

        _accept = accept;

    }



    [HttpPost]

    [ProducesResponseType(typeof(SubmissionAcceptedDto), StatusCodes.Status201Created)]

    public async Task<IActionResult> PostAsync(CancellationToken cancellationToken)

    {

        Response.Headers.CacheControl = "no-store";

        SubmissionRequestGuard.ApplyRequestSizeLimit(HttpContext, _transport.ServiceRequestLimitBytes);



        try

        {

            if (!SubmissionMultipartParser.TryValidateEnvelope(Request, _transport, out var boundary))

            {

                throw SubmissionException.Validation("The request media type is invalid.");

            }



            var idempotencyKey = SubmissionRequestGuard.ReadIdempotencyKey(Request);

            var turnstileToken = SubmissionRequestGuard.ReadTurnstileToken(Request);



            if (!_readiness.ServiceRequestsAreEffectivelyEnabled)

            {

                throw SubmissionException.SurfaceDisabled();

            }



            var permit = await _permits.AcquireAsync(

                SubmissionRouteKind.ServiceRequest,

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

                    TurnstileActions.ServiceRequest,

                    cancellationToken);



                var known = await _store.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);



                await using var spool = _spoolFactory.Create(SubmissionRouteKind.ServiceRequest);

                using var multipartCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

                multipartCts.CancelAfter(_cleanup.MultipartBodyTimeout);

                var body = await SubmissionMultipartParser.ReadAsync(

                    Request,

                    boundary,

                    spool,

                    _transport,

                    SubmissionFieldNames.ServiceScalarFields,

                    SubmissionFieldNames.ServiceFileFields,

                    allowRepeatedFiles: true,

                    SubmissionLimits.MaxServiceAttachmentTotalBytes,

                    multipartCts.Token);



                if (body.Files.Count > SubmissionLimits.MaxServiceAttachmentCount)

                {

                    throw SubmissionException.FileTooLarge();

                }



                var normalizedPreview = ServiceRequestValidator.Normalize(

                    body.Scalars,

                    _readiness.PublicPrivacyPolicyVersion);

                var selection = await _selectionLookup.FindAsync(

                    normalizedPreview.DepartmentSlug,

                    normalizedPreview.ServiceSlug,

                    cancellationToken);

                if (selection is null && known is null)

                {

                    throw SubmissionException.SelectionStale();

                }



                using var inspectionCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

                inspectionCts.CancelAfter(_cleanup.FileInspectionTimeout);

                var attachments = new InspectedUpload[body.Files.Count];

                for (var index = 0; index < body.Files.Count; index++)

                {

                    attachments[index] = await UploadedFileInspector.InspectServiceAttachmentAsync(

                        body.Files[index].LocalPath,

                        body.Files[index].FileName,

                        body.Files[index].DeclaredContentType,

                        inspectionCts.Token);

                }



                var accepted = await _accept.ExecuteAsync(

                    new ServiceRequestAcceptanceCommand

                    {

                        IdempotencyKey = idempotencyKey,

                        ScalarFields = body.Scalars,

                        Attachments = attachments,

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
