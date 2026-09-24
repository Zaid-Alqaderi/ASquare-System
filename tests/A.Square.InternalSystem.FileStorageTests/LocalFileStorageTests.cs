using A.Square.InternalSystem.FileStorage;
using A.Square.InternalSystem.FileStorage.Infrastructure;

namespace A.Square.InternalSystem.FileStorageTests;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly DirectoryInfo _root;
    private readonly LocalFileStorage _storage;
    private CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public LocalFileStorageTests()
    {
        _root = Directory.CreateTempSubdirectory("asq-filestorage-");
        _storage = new LocalFileStorage(_root.FullName, TimeProvider.System);
    }

    public void Dispose()
    {
        try
        {
            _root.Delete(recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup for temp test directories.
        }
    }

    [Fact]
    public async Task SaveAsync_stores_file_and_returns_metadata()
    {
        await using var content = new MemoryStream("hello"u8.ToArray());

        var stored = await _storage.SaveAsync(content, "report.pdf", "imports", CancellationToken);

        Assert.NotEqual(Guid.Empty, stored.Id);
        Assert.Equal("report.pdf", stored.OriginalFileName);
        Assert.EndsWith(".pdf", stored.StoredFileName, StringComparison.Ordinal);
        Assert.Equal("imports/" + stored.StoredFileName, stored.RelativePath);
        Assert.Equal(5, stored.Size);
        Assert.Equal("application/pdf", stored.ContentType);
        Assert.True(File.Exists(Path.Combine(_root.FullName, stored.RelativePath.Replace('/', Path.DirectorySeparatorChar))));
    }

    [Fact]
    public async Task SaveAsync_creates_missing_directories()
    {
        await using var content = new MemoryStream("x"u8.ToArray());

        var stored = await _storage.SaveAsync(content, "a.txt", "deep/nested/path", CancellationToken);

        var absolute = Path.Combine(_root.FullName, "deep", "nested", "path", stored.StoredFileName);
        Assert.True(File.Exists(absolute));
    }

    [Fact]
    public async Task SaveAsync_does_not_overwrite_when_saving_multiple_times()
    {
        await using var first = new MemoryStream("one"u8.ToArray());
        await using var second = new MemoryStream("two"u8.ToArray());

        var firstStored = await _storage.SaveAsync(first, "same.txt", "batch", CancellationToken);
        var secondStored = await _storage.SaveAsync(second, "same.txt", "batch", CancellationToken);

        Assert.NotEqual(firstStored.StoredFileName, secondStored.StoredFileName);
        Assert.Equal("same.txt", firstStored.OriginalFileName);
        Assert.Equal("same.txt", secondStored.OriginalFileName);
        Assert.True(await _storage.ExistsAsync(firstStored.RelativePath, CancellationToken));
        Assert.True(await _storage.ExistsAsync(secondStored.RelativePath, CancellationToken));
    }

    [Fact]
    public async Task SaveAsync_preserves_original_filename_in_metadata()
    {
        await using var content = new MemoryStream("data"u8.ToArray());

        var stored = await _storage.SaveAsync(content, "My Document.PDF", cancellationToken: CancellationToken);

        Assert.Equal("My Document.PDF", stored.OriginalFileName);
        Assert.NotEqual(stored.OriginalFileName, stored.StoredFileName);
    }

    [Fact]
    public async Task OpenReadAsync_returns_stored_content()
    {
        var payload = "read-back-test"u8.ToArray();
        await using (var content = new MemoryStream(payload))
        {
            var stored = await _storage.SaveAsync(content, "note.txt", cancellationToken: CancellationToken);
            await using var readStream = await _storage.OpenReadAsync(stored.RelativePath, CancellationToken);
            using var buffer = new MemoryStream();
            await readStream.CopyToAsync(buffer, CancellationToken);
            Assert.Equal(payload, buffer.ToArray());
        }
    }

    [Fact]
    public async Task ExistsAsync_returns_true_for_stored_file()
    {
        await using var content = new MemoryStream("z"u8.ToArray());
        var stored = await _storage.SaveAsync(content, "exists.bin", cancellationToken: CancellationToken);

        Assert.True(await _storage.ExistsAsync(stored.RelativePath, CancellationToken));
        Assert.False(await _storage.ExistsAsync("missing/file.bin", CancellationToken));
    }

    [Fact]
    public async Task DeleteAsync_removes_stored_file()
    {
        await using var content = new MemoryStream("z"u8.ToArray());
        var stored = await _storage.SaveAsync(content, "delete-me.txt", cancellationToken: CancellationToken);

        await _storage.DeleteAsync(stored.RelativePath, CancellationToken);

        Assert.False(await _storage.ExistsAsync(stored.RelativePath, CancellationToken));
    }

    [Fact]
    public async Task SaveFolderAsync_imports_all_files_recursively()
    {
        var source = Directory.CreateTempSubdirectory("asq-import-source-");
        try
        {
            Directory.CreateDirectory(Path.Combine(source.FullName, "nested"));
            await File.WriteAllTextAsync(Path.Combine(source.FullName, "document.pdf"), "pdf", CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(source.FullName, "image.png"), "png", CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(source.FullName, "nested", "file.txt"), "txt", CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(source.FullName, "nested", "another.pdf"), "pdf2", CancellationToken);

            var folder = await _storage.SaveFolderAsync(source.FullName, "imports", CancellationToken);

            Assert.Equal(4, folder.FileCount);
            Assert.True(folder.TotalSize > 0);
            Assert.StartsWith("imports/", folder.RelativePath, StringComparison.Ordinal);
            Assert.Contains(folder.Files, file => file.RelativePath.EndsWith("/document.pdf", StringComparison.Ordinal));
            Assert.Contains(folder.Files, file => file.RelativePath.Contains("/nested/file.txt", StringComparison.Ordinal));
        }
        finally
        {
            source.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SaveFolderAsync_preserves_nested_folder_structure()
    {
        var source = Directory.CreateTempSubdirectory("asq-import-nested-");
        try
        {
            var nested = Path.Combine(source.FullName, "nested");
            Directory.CreateDirectory(nested);
            await File.WriteAllTextAsync(Path.Combine(nested, "file.txt"), "nested", CancellationToken);

            var folder = await _storage.SaveFolderAsync(source.FullName, "imports", CancellationToken);
            var folderName = folder.RelativePath.Split('/').Last();
            var nestedFile = Path.Combine(_root.FullName, "imports", folderName, "nested", "file.txt");

            Assert.True(File.Exists(nestedFile));
        }
        finally
        {
            source.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_rejects_path_traversal_in_relative_directory()
    {
        await using var content = new MemoryStream("x"u8.ToArray());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _storage.SaveAsync(content, "safe.txt", "../outside", CancellationToken));
    }

    [Fact]
    public async Task OpenReadAsync_rejects_absolute_paths()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _storage.OpenReadAsync("/etc/passwd", CancellationToken));
    }

    [Fact]
    public async Task SaveFolderAsync_handles_empty_folder()
    {
        var source = Directory.CreateTempSubdirectory("asq-import-empty-");
        try
        {
            var folder = await _storage.SaveFolderAsync(source.FullName, "imports", CancellationToken);

            Assert.Equal(0, folder.FileCount);
            Assert.Equal(0, folder.TotalSize);
            Assert.Empty(folder.Files);
            Assert.True(Directory.Exists(Path.Combine(_root.FullName, folder.RelativePath.Replace('/', Path.DirectorySeparatorChar))));
        }
        finally
        {
            source.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_streams_large_content_without_loading_entire_payload_in_memory()
    {
        var sourceFile = Path.Combine(_root.FullName, "large-source.bin");
        const int chunkSize = 1024 * 1024;
        const int chunkCount = 3;
        await using (var writer = new FileStream(sourceFile, FileMode.Create, FileAccess.Write, FileShare.None, chunkSize, true))
        {
            var chunk = new byte[chunkSize];
            for (var i = 0; i < chunkCount; i++)
            {
                chunk[0] = (byte)i;
                await writer.WriteAsync(chunk, CancellationToken);
            }
        }

        await using var readStream = new FileStream(sourceFile, FileMode.Open, FileAccess.Read, FileShare.Read, chunkSize, true);
        var stored = await _storage.SaveAsync(new NonSeekableStreamWrapper(readStream), "large.bin", cancellationToken: CancellationToken);

        Assert.Equal((long)chunkSize * chunkCount, stored.Size);
        var storedPath = Path.Combine(_root.FullName, stored.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.Equal((long)chunkSize * chunkCount, new FileInfo(storedPath).Length);
    }

    [Fact]
    public async Task SaveAsync_removes_partial_file_when_source_read_fails()
    {
        await using var content = new ThrowingReadStream();

        await Assert.ThrowsAsync<IOException>(() =>
            _storage.SaveAsync(content, "partial.bin", "failed", CancellationToken));

        var failedDirectory = Path.Combine(_root.FullName, "failed");
        Assert.True(!Directory.Exists(failedDirectory)
            || !Directory.EnumerateFiles(failedDirectory).Any());
    }

    private sealed class ThrowingReadStream : Stream
    {
        private bool _firstRead = true;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            if (_firstRead)
            {
                _firstRead = false;
                buffer.Span[0] = 1;
                return ValueTask.FromResult(1);
            }

            return ValueTask.FromException<int>(new IOException("read failed"));
        }

        public override void Flush() => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class NonSeekableStreamWrapper : Stream
    {
        private readonly Stream _inner;

        public NonSeekableStreamWrapper(Stream inner) => _inner = inner;

        public override bool CanRead => _inner.CanRead;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => throw new NotSupportedException();
        }

        public override void Flush() => _inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            _inner.ReadAsync(buffer, offset, count, cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            _inner.ReadAsync(buffer, cancellationToken);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
