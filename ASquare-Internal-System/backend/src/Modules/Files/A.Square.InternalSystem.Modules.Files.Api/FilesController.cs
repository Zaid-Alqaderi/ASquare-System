using A.Square.InternalSystem.Modules.Files.Application;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Modules.Files.Api;

[ApiController]
[Route("api/v1/files")]
public sealed class FilesController : ControllerBase
{
    private const string CorrelationHeader = "X-Correlation-Id";
    private readonly IEmployeeIdentityHandoff _identityHandoff;
    private readonly IEmployeeIdentityResolver _identityResolver;
    private readonly IFilesService _files;

    public FilesController(
        IFilesService files,
        IEmployeeIdentityHandoff identityHandoff,
        IEmployeeIdentityResolver identityResolver)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _identityHandoff = identityHandoff ?? throw new ArgumentNullException(nameof(identityHandoff));
        _identityResolver = identityResolver ?? throw new ArgumentNullException(nameof(identityResolver));
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FileResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<FileResponse>>> List(
        [FromQuery] bool includeArchived = false,
        [FromQuery] Guid? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        var files = await _files.ListAsync(employeeId, includeArchived, cancellationToken, departmentId);
        return Ok(files.Select(FileResponseMapper.Map).ToArray());
    }

    [HttpGet("{repositoryFileId:guid}")]
    [ProducesResponseType(typeof(FileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FileResponse>> Get(
        Guid repositoryFileId,
        [FromQuery] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        return Ok(FileResponseMapper.Map(await _files.GetAsync(employeeId, repositoryFileId, includeArchived, cancellationToken)));
    }

    [HttpGet("{repositoryFileId:guid}/versions")]
    [ProducesResponseType(typeof(IReadOnlyList<FileVersionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<FileVersionResponse>>> Versions(
        Guid repositoryFileId,
        [FromQuery] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        var versions = await _files.GetVersionsAsync(employeeId, repositoryFileId, includeArchived, cancellationToken);
        return Ok(versions.Select(FileResponseMapper.Map).ToArray());
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(FileResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<FileResponse>> Upload(
        [FromForm] UploadFileRequest request,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        var file = request.File;
        if (file is null)
        {
            return BadRequest("A file is required.");
        }

        if (request.VisibilityScope is null)
        {
            return BadRequest("VisibilityScope is required.");
        }

        await using var content = file.OpenReadStream();
        var result = await _files.UploadAsync(
            new UploadFileCommand(
                employeeId,
                file.FileName,
                file.ContentType,
                file.Length,
                content,
                request.DisplayName,
                request.Description,
                GetCorrelationId(),
                request.VisibilityScope.Value),
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { repositoryFileId = result.Id }, FileResponseMapper.Map(result));
    }

    [HttpPatch("{repositoryFileId:guid}")]
    [ProducesResponseType(typeof(FileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FileResponse>> Rename(
        Guid repositoryFileId,
        [FromBody] RenameFileRequest request,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        var result = await _files.RenameAsync(
            new RenameFileCommand(
                employeeId,
                repositoryFileId,
                request.RowVersion,
                request.DisplayName ?? string.Empty,
                request.Description,
                GetCorrelationId()),
            cancellationToken);
        return Ok(FileResponseMapper.Map(result));
    }

    [HttpPost("{repositoryFileId:guid}/replace")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(FileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<FileResponse>> Replace(
        Guid repositoryFileId,
        [FromForm] ReplaceFileRequest request,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        var file = request.File;
        if (file is null)
        {
            return BadRequest("A file is required.");
        }

        await using var content = file.OpenReadStream();
        var result = await _files.ReplaceAsync(
            new ReplaceFileCommand(
                employeeId,
                repositoryFileId,
                request.RowVersion,
                file.FileName,
                file.ContentType,
                file.Length,
                content,
                GetCorrelationId()),
            cancellationToken);
        return Ok(FileResponseMapper.Map(result));
    }

    [HttpPost("{repositoryFileId:guid}/archive")]
    [ProducesResponseType(typeof(FileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FileResponse>> Archive(
        Guid repositoryFileId,
        [FromBody] ChangeFileRequest request,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        var result = await _files.ArchiveAsync(
            new ArchiveFileCommand(employeeId, repositoryFileId, request.RowVersion, GetCorrelationId()),
            cancellationToken);
        return Ok(FileResponseMapper.Map(result));
    }

    [HttpPost("{repositoryFileId:guid}/restore")]
    [ProducesResponseType(typeof(FileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FileResponse>> Restore(
        Guid repositoryFileId,
        [FromBody] ChangeFileRequest request,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        var result = await _files.RestoreAsync(
            new RestoreFileCommand(employeeId, repositoryFileId, request.RowVersion, GetCorrelationId()),
            cancellationToken);
        return Ok(FileResponseMapper.Map(result));
    }

    [HttpGet("{repositoryFileId:guid}/download")]
    [Produces("application/octet-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Download(
        Guid repositoryFileId,
        [FromQuery] Guid? versionId = null,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        var download = await _files.DownloadAsync(
            employeeId,
            repositoryFileId,
            versionId,
            GetCorrelationId(),
            cancellationToken);
        return File(download.Content, download.ContentType, download.OriginalFileName, enableRangeProcessing: false);
    }

    private Guid GetCorrelationId() =>
        Guid.TryParse(Request.Headers[CorrelationHeader].ToString(), out var correlationId)
            ? correlationId
            : Guid.NewGuid();

    private async Task<(bool Resolved, Guid EmployeeId)> ResolveEmployeeIdAsync(
        CancellationToken cancellationToken)
    {
        if (!_identityHandoff.TryGetExternalSubject(HttpContext, out var subject))
        {
            return (false, default);
        }

        var employeeId = await _identityResolver.ResolveAsync(subject, cancellationToken);
        return employeeId is null ? (false, default) : (true, employeeId.Value);
    }
}
