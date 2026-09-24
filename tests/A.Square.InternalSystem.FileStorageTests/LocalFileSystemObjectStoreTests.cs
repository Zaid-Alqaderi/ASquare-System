using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Infrastructure;

namespace A.Square.InternalSystem.FileStorageTests;

public sealed class LocalFileSystemObjectStoreTests : IDisposable
{
    private const string Container = "test-files";
    private const string Sha256 = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824";
    private readonly DirectoryInfo _root;
    private readonly LocalFileSystemObjectStore _store;
    private CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public LocalFileSystemObjectStoreTests()
    {
        _root = Directory.CreateTempSubdirectory("asq-filestorage-");
        _store = new LocalFileSystemObjectStore(_root.FullName, Container);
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
    public async Task Upload_then_read_round_trips_content_under_the_container()
    {
        await using var content = new MemoryStream("hello"u8.ToArray());

        await _store.UploadAsync(Container, "imports/report.pdf", content, "application/pdf", 5, Sha256, CancellationToken);

        Assert.True(File.Exists(Path.Combine(_root.FullName, Container, "imports", "report.pdf")));
        await using var read = await _store.OpenReadAsync(Container, "imports/report.pdf", CancellationToken);
        using var reader = new StreamReader(read);
        Assert.Equal("hello", await reader.ReadToEndAsync(CancellationToken));
    }

    [Fact]
    public async Task Exists_and_delete_reflect_the_stored_object_and_delete_is_idempotent()
    {
        await using var content = new MemoryStream("x"u8.ToArray());
        await _store.UploadAsync(Container, "a.txt", content, "text/plain", 1, Sha256, CancellationToken);
        Assert.True(await _store.ExistsAsync(Container, "a.txt", CancellationToken));

        await _store.DeleteIfExistsAsync(Container, "a.txt", CancellationToken);
        await _store.DeleteIfExistsAsync(Container, "a.txt", CancellationToken);

        Assert.False(await _store.ExistsAsync(Container, "a.txt", CancellationToken));
    }

    [Fact]
    public async Task Upload_does_not_overwrite_an_existing_object()
    {
        await using var first = new MemoryStream("one"u8.ToArray());
        await using var second = new MemoryStream("two"u8.ToArray());
        await _store.UploadAsync(Container, "a.txt", first, "text/plain", 3, Sha256, CancellationToken);

        await Assert.ThrowsAnyAsync<IOException>(() =>
            _store.UploadAsync(Container, "a.txt", second, "text/plain", 3, Sha256, CancellationToken));

        await using var read = await _store.OpenReadAsync(Container, "a.txt", CancellationToken);
        using var reader = new StreamReader(read);
        Assert.Equal("one", await reader.ReadToEndAsync(CancellationToken));
    }

    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("nested/../../escape.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("C:evil.txt")]
    public async Task Path_traversal_and_rooted_keys_are_rejected(string blobKey)
    {
        await using var content = new MemoryStream("x"u8.ToArray());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _store.UploadAsync(Container, blobKey, content, "text/plain", 1, Sha256, CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _store.OpenReadAsync(Container, blobKey, CancellationToken));
    }

    [Fact]
    public async Task Reading_a_missing_object_throws_not_found()
    {
        await Assert.ThrowsAsync<FileStorageNotFoundException>(() =>
            _store.OpenReadAsync(Container, "missing.txt", CancellationToken));
    }

    [Fact]
    public async Task Upload_removes_the_partial_file_when_the_source_read_fails()
    {
        await using var failing = new ThrowingStream();

        await Assert.ThrowsAsync<IOException>(() =>
            _store.UploadAsync(Container, "broken.bin", failing, "application/octet-stream", 10, Sha256, CancellationToken));

        Assert.False(await _store.ExistsAsync(Container, "broken.bin", CancellationToken));
        var containerPath = Path.Combine(_root.FullName, Container);
        Assert.Empty(Directory.Exists(containerPath) ? Directory.GetFiles(containerPath, "*", SearchOption.AllDirectories) : []);
    }

    [Fact]
    public void Constructing_the_store_does_not_create_the_storage_root()
    {
        var probe = Path.Combine(_root.FullName, "not-created-yet");

        _ = new LocalFileSystemObjectStore(probe, Container);

        Assert.False(Directory.Exists(probe));
    }

    private sealed class ThrowingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("read failed");
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("read failed");
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
