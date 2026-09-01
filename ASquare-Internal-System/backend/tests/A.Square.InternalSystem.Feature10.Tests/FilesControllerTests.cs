using A.Square.InternalSystem.Modules.Files.Api;
using A.Square.InternalSystem.Modules.Files.Application;
using A.Square.InternalSystem.Modules.Files.Domain;
using A.Square.InternalSystem.Foundation.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Feature10.Tests;

public sealed class FilesControllerTests
{
    [Fact]
    public async Task Missing_identity_handoff_header_returns_unauthorized()
    {
        var controller = new FilesController(
            new NonInvokedFilesService(),
            new MissingEmployeeIdentityHandoff(),
            new MissingEmployeeIdentityResolver())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext(),
            },
        };

        var result = await controller.List(cancellationToken: CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result.Result);
    }

    [Fact]
    public async Task Resolved_external_subject_is_the_only_identity_passed_to_the_files_service()
    {
        var expectedEmployeeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var subject = new ExternalIdentitySubject("test-provider", "test-tenant", "subject-1");
        var files = new CapturingFilesService();
        var resolver = new TestEmployeeIdentityResolver();
        resolver.Add(subject, expectedEmployeeId);
        var controller = new FilesController(files, new FixedEmployeeIdentityHandoff(subject), resolver)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext(),
            },
        };

        var result = await controller.List(cancellationToken: CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(expectedEmployeeId, files.LastActorEmployeeId);
    }

    [Fact]
    public async Task Department_filter_is_forwarded_to_the_files_service()
    {
        var expectedDepartmentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var files = new CapturingFilesService();
        var controller = new FilesController(
            files,
            new FixedEmployeeIdentityHandoff(new ExternalIdentitySubject("test-provider", "test-tenant", "subject-1")),
            new FixedEmployeeIdentityResolver(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext(),
            },
        };

        var result = await controller.List(
            departmentId: expectedDepartmentId,
            cancellationToken: CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(expectedDepartmentId, files.LastDepartmentId);
    }

    [Fact]
    public async Task Upload_forwards_the_selected_visibility_without_a_client_department_id()
    {
        var files = new CapturingFilesService();
        var controller = new FilesController(
            files,
            new FixedEmployeeIdentityHandoff(new ExternalIdentitySubject("test-provider", "test-tenant", "subject-1")),
            new FixedEmployeeIdentityResolver(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext(),
            },
        };
        await using var content = new MemoryStream("%PDF-"u8.ToArray());
        var request = new UploadFileRequest
        {
            File = new FormFile(content, 0, content.Length, "file", "contract.pdf")
            {
                ContentType = "application/pdf",
            },
            VisibilityScope = FileVisibilityScope.Department,
        };

        var result = await controller.Upload(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(FileVisibilityScope.Department, files.LastUploadCommand?.VisibilityScope);
    }

    [Fact]
    public async Task Unlinked_external_subject_returns_unauthorized()
    {
        var controller = new FilesController(
            new NonInvokedFilesService(),
            new FixedEmployeeIdentityHandoff(new ExternalIdentitySubject("test-provider", null, "unknown")),
            new MissingEmployeeIdentityResolver())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext(),
            },
        };

        var result = await controller.List(cancellationToken: CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result.Result);
    }

    private sealed class NonInvokedFilesService : IFilesService
    {
        public Task<IReadOnlyList<RepositoryFileSnapshot>> ListAsync(Guid actorEmployeeId, bool includeArchived, CancellationToken cancellationToken, Guid? departmentId = null) => UnexpectedCall<IReadOnlyList<RepositoryFileSnapshot>>();

        public Task<RepositoryFileSnapshot> GetAsync(Guid actorEmployeeId, Guid repositoryFileId, bool includeArchived, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<IReadOnlyList<RepositoryFileVersionSnapshot>> GetVersionsAsync(Guid actorEmployeeId, Guid repositoryFileId, bool includeArchived, CancellationToken cancellationToken) => UnexpectedCall<IReadOnlyList<RepositoryFileVersionSnapshot>>();

        public Task<RepositoryFileSnapshot> UploadAsync(UploadFileCommand command, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<RepositoryFileSnapshot> RenameAsync(RenameFileCommand command, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<RepositoryFileSnapshot> ReplaceAsync(ReplaceFileCommand command, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<RepositoryFileSnapshot> ArchiveAsync(ArchiveFileCommand command, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<RepositoryFileSnapshot> RestoreAsync(RestoreFileCommand command, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<FileDownload> DownloadAsync(Guid actorEmployeeId, Guid repositoryFileId, Guid? versionId, Guid correlationId, CancellationToken cancellationToken) => UnexpectedCall<FileDownload>();

        private static Task<T> UnexpectedCall<T>() =>
            Task.FromException<T>(new InvalidOperationException("The service should not be called for an unauthenticated request."));
    }

    private sealed class MissingEmployeeIdentityHandoff : IEmployeeIdentityHandoff
    {
        public bool TryGetExternalSubject(HttpContext httpContext, out ExternalIdentitySubject subject)
        {
            subject = default!;
            return false;
        }
    }

    private sealed class FixedEmployeeIdentityHandoff(ExternalIdentitySubject subject) : IEmployeeIdentityHandoff
    {
        public bool TryGetExternalSubject(HttpContext httpContext, out ExternalIdentitySubject resolvedSubject)
        {
            resolvedSubject = subject;
            return true;
        }
    }

    private sealed class CapturingFilesService : IFilesService
    {
        public Guid LastActorEmployeeId { get; private set; }

        public Guid? LastDepartmentId { get; private set; }

        public UploadFileCommand? LastUploadCommand { get; private set; }

        public Task<IReadOnlyList<RepositoryFileSnapshot>> ListAsync(Guid actorEmployeeId, bool includeArchived, CancellationToken cancellationToken, Guid? departmentId = null)
        {
            LastActorEmployeeId = actorEmployeeId;
            LastDepartmentId = departmentId;
            return Task.FromResult<IReadOnlyList<RepositoryFileSnapshot>>([]);
        }

        public Task<RepositoryFileSnapshot> GetAsync(Guid actorEmployeeId, Guid repositoryFileId, bool includeArchived, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<IReadOnlyList<RepositoryFileVersionSnapshot>> GetVersionsAsync(Guid actorEmployeeId, Guid repositoryFileId, bool includeArchived, CancellationToken cancellationToken) => UnexpectedCall<IReadOnlyList<RepositoryFileVersionSnapshot>>();

        public Task<RepositoryFileSnapshot> UploadAsync(UploadFileCommand command, CancellationToken cancellationToken)
        {
            LastUploadCommand = command;
            var versionId = Guid.NewGuid();
            var storedObject = new StoredFileObjectSnapshot(
                Guid.NewGuid(),
                "container",
                "key",
                command.ContentType,
                command.DeclaredSizeBytes ?? 0,
                new string('a', 64),
                FileScanStatus.Clean,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow);
            var version = new RepositoryFileVersionSnapshot(
                versionId,
                1,
                storedObject.Id,
                command.OriginalFileName,
                command.ActorEmployeeId,
                DateTimeOffset.UtcNow,
                storedObject);
            return Task.FromResult(new RepositoryFileSnapshot(
                Guid.NewGuid(),
                command.DisplayName ?? command.OriginalFileName,
                command.Description,
                command.ActorEmployeeId,
                versionId,
                command.VisibilityScope,
                null,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                null,
                null,
                1,
                version));
        }

        public Task<RepositoryFileSnapshot> RenameAsync(RenameFileCommand command, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<RepositoryFileSnapshot> ReplaceAsync(ReplaceFileCommand command, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<RepositoryFileSnapshot> ArchiveAsync(ArchiveFileCommand command, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<RepositoryFileSnapshot> RestoreAsync(RestoreFileCommand command, CancellationToken cancellationToken) => UnexpectedCall<RepositoryFileSnapshot>();

        public Task<FileDownload> DownloadAsync(Guid actorEmployeeId, Guid repositoryFileId, Guid? versionId, Guid correlationId, CancellationToken cancellationToken) => UnexpectedCall<FileDownload>();

        private static Task<T> UnexpectedCall<T>() =>
            Task.FromException<T>(new InvalidOperationException("The service should not be called for this controller test."));
    }

    private sealed class MissingEmployeeIdentityResolver : IEmployeeIdentityResolver
    {
        public Task<Guid?> ResolveAsync(ExternalIdentitySubject subject, CancellationToken cancellationToken) =>
            Task.FromResult<Guid?>(null);
    }

    private sealed class FixedEmployeeIdentityResolver(Guid employeeId) : IEmployeeIdentityResolver
    {
        public Task<Guid?> ResolveAsync(ExternalIdentitySubject subject, CancellationToken cancellationToken) =>
            Task.FromResult<Guid?>(employeeId);
    }
}
