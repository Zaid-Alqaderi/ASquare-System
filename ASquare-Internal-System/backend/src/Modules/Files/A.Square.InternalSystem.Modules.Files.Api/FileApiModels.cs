using A.Square.InternalSystem.Modules.Files.Domain;
using Microsoft.AspNetCore.Http;

namespace A.Square.InternalSystem.Modules.Files.Api;

public sealed class UploadFileRequest
{
    public string? DisplayName { get; set; }

    public string? Description { get; set; }

    public FileVisibilityScope? VisibilityScope { get; set; }

    public IFormFile? File { get; set; }
}

public sealed class ReplaceFileRequest
{
    public long RowVersion { get; set; }

    public IFormFile? File { get; set; }
}

public sealed class ChangeFileRequest
{
    public long RowVersion { get; set; }
}

public sealed class RenameFileRequest
{
    public long RowVersion { get; set; }

    public string? DisplayName { get; set; }

    public string? Description { get; set; }
}
