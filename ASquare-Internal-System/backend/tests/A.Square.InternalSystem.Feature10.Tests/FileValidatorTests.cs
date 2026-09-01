using A.Square.InternalSystem.Modules.Files.Application;

namespace A.Square.InternalSystem.Feature10.Tests;

public sealed class FileValidatorTests
{
    private static FileValidator CreateValidator() => new(new FileUploadPolicy
    {
        MaxFileSizeBytes = 16,
    });

    [Fact]
    public async Task Rejects_path_traversal_in_original_name()
    {
        var validator = CreateValidator();

        await Assert.ThrowsAsync<FileValidationException>(() => validator.ValidateAndBufferAsync(
            "..\\secret.pdf",
            "application/pdf",
            5,
            new MemoryStream("%PDF-"u8.ToArray()),
            null,
            null,
            CancellationToken.None));
    }

    [Fact]
    public async Task Rejects_known_type_when_magic_bytes_do_not_match()
    {
        var validator = CreateValidator();

        await Assert.ThrowsAsync<FileValidationException>(() => validator.ValidateAndBufferAsync(
            "document.pdf",
            "application/pdf",
            5,
            new MemoryStream("hello"u8.ToArray()),
            null,
            null,
            CancellationToken.None));
    }

    [Fact]
    public async Task Rejects_content_above_technical_limit()
    {
        var validator = CreateValidator();

        await Assert.ThrowsAsync<FileTooLargeException>(() => validator.ValidateAndBufferAsync(
            "document.txt",
            "text/plain",
            17,
            new MemoryStream(new byte[17]),
            null,
            null,
            CancellationToken.None));
    }

    [Fact]
    public async Task Rejects_declared_size_that_does_not_match_content()
    {
        var validator = CreateValidator();

        await Assert.ThrowsAsync<FileValidationException>(() => validator.ValidateAndBufferAsync(
            "document.txt",
            "text/plain",
            4,
            new MemoryStream("ok"u8.ToArray()),
            null,
            null,
            CancellationToken.None));
    }

    [Fact]
    public async Task Rejects_invalid_metadata()
    {
        var validator = CreateValidator();

        await Assert.ThrowsAsync<FileValidationException>(() => validator.ValidateAndBufferAsync(
            "document.txt",
            "text/plain",
            2,
            new MemoryStream("ok"u8.ToArray()),
            "\n",
            null,
            CancellationToken.None));
    }
}
