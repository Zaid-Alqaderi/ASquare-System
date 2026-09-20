using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Infrastructure;

namespace A.Square.InternalSystem.FilesRepository.UnitTests;

public sealed class LocalFileSystemObjectStoreContainmentTests
{
    [Fact]
    public async Task Rejects_path_traversal_keys_and_supports_roundtrip()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var root = Path.Combine(Path.GetTempPath(), "a-square-files-tests", Guid.NewGuid().ToString("N"));
        var store = new LocalFileSystemObjectStore(root, "internal-files");
        var key = $"repository/{Guid.NewGuid():N}/{Guid.NewGuid():N}";

        await using (var upload = new MemoryStream("hello"u8.ToArray()))
        {
            await store.UploadAsync(
                store.ContainerName,
                key,
                upload,
                "text/plain",
                5,
                new string('a', 64),
                cancellationToken);
        }

        Assert.True(await store.ExistsAsync(store.ContainerName, key, cancellationToken));
        {
            await using var read = await store.OpenReadAsync(store.ContainerName, key, cancellationToken);
            using var reader = new StreamReader(read);
            Assert.Equal("hello", await reader.ReadToEndAsync(cancellationToken));
        }

        await Assert.ThrowsAnyAsync<Exception>(() =>
            store.UploadAsync(
                store.ContainerName,
                "../escape.txt",
                Stream.Null,
                "text/plain",
                1,
                new string('a', 64),
                cancellationToken));

        await Assert.ThrowsAnyAsync<Exception>(() =>
            store.OpenReadAsync(store.ContainerName, $"..{Path.DirectorySeparatorChar}escape.txt", cancellationToken));

        await store.DeleteIfExistsAsync(store.ContainerName, key, cancellationToken);
        Assert.False(await store.ExistsAsync(store.ContainerName, key, cancellationToken));
    }
}
