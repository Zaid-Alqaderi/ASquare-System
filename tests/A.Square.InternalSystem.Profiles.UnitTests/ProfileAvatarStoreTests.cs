using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.Profiles.Infrastructure;

namespace A.Square.InternalSystem.Profiles.UnitTests;

public sealed class ProfileAvatarStoreTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8];
    private static readonly byte[] Webp = [.. "RIFF"u8, 9, 9, 9, 9, .. "WEBP"u8, 1, 2];

    private readonly Guid _employee = Guid.NewGuid();

    private static ObjectStoreProfileAvatarStore Store(out InMemoryFileObjectStore objectStore)
    {
        objectStore = new InMemoryFileObjectStore();
        return new ObjectStoreProfileAvatarStore(objectStore);
    }

    private static Task<ProfileAvatarSaveResult> Save(ObjectStoreProfileAvatarStore store, Guid id, byte[] bytes) =>
        store.SaveAsync(id, new MemoryStream(bytes), TestContext.Current.CancellationToken);

    [Theory]
    [MemberData(nameof(SupportedImages))]
    public async Task Save_stores_the_image_under_the_employee_id_and_serves_it_back(byte[] bytes, string extension, string contentType)
    {
        var store = Store(out var objectStore);

        Assert.IsType<ProfileAvatarSaveResult.Success>(await Save(store, _employee, bytes));

        Assert.True(await objectStore.ExistsAsync(
            ObjectStoreProfileAvatarStore.StorageContainer,
            $"{_employee:D}.{extension}",
            TestContext.Current.CancellationToken));
        var avatar = (await store.OpenAsync(_employee, TestContext.Current.CancellationToken))!;
        await using var content = avatar.Content;
        Assert.Equal(contentType, avatar.ContentType);
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, TestContext.Current.CancellationToken);
        Assert.Equal(bytes, copy.ToArray());
    }

    public static TheoryData<byte[], string, string> SupportedImages() => new()
    {
        { Png, "png", "image/png" },
        { Jpeg, "jpg", "image/jpeg" },
        { Webp, "webp", "image/webp" },
    };

    [Fact]
    public async Task Saving_again_overwrites_in_place_and_keeps_no_other_object()
    {
        var store = Store(out var objectStore);
        await Save(store, _employee, Png);
        byte[] replacement = [.. Png, 7, 7, 7];

        await Save(store, _employee, replacement);

        Assert.Equal(1, objectStore.ObjectCount);
        Assert.True(await objectStore.ExistsAsync(
            ObjectStoreProfileAvatarStore.StorageContainer,
            $"{_employee:D}.png",
            TestContext.Current.CancellationToken));
        var avatar = (await store.OpenAsync(_employee, TestContext.Current.CancellationToken))!;
        await using var content = avatar.Content;
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, TestContext.Current.CancellationToken);
        Assert.Equal(replacement, copy.ToArray());
    }

    [Fact]
    public async Task Saving_a_different_format_removes_the_previous_extension()
    {
        var store = Store(out var objectStore);
        await Save(store, _employee, Png);

        await Save(store, _employee, Jpeg);

        Assert.False(await objectStore.ExistsAsync(
            ObjectStoreProfileAvatarStore.StorageContainer,
            $"{_employee:D}.png",
            TestContext.Current.CancellationToken));
        Assert.True(await objectStore.ExistsAsync(
            ObjectStoreProfileAvatarStore.StorageContainer,
            $"{_employee:D}.jpg",
            TestContext.Current.CancellationToken));
        var avatar = (await store.OpenAsync(_employee, TestContext.Current.CancellationToken))!;
        await using var content = avatar.Content;
        Assert.Equal("image/jpeg", avatar.ContentType);
    }

    [Fact]
    public async Task Another_employees_avatar_is_untouched()
    {
        var store = Store(out var objectStore);
        var other = Guid.NewGuid();
        await Save(store, other, Png);

        await Save(store, _employee, Jpeg);

        Assert.True(await objectStore.ExistsAsync(
            ObjectStoreProfileAvatarStore.StorageContainer,
            $"{other:D}.png",
            TestContext.Current.CancellationToken));
        Assert.Null(await store.OpenAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_rejected_upload_leaves_the_existing_avatar_alone()
    {
        var store = Store(out var objectStore);
        await Save(store, _employee, Png);

        var notAnImage = await Save(store, _employee, "<svg onload=alert(1)/>"u8.ToArray());
        var empty = await Save(store, _employee, []);
        var tooLarge = await Save(store, _employee, [.. Png, .. new byte[ProfileAvatarPolicy.MaxBytes]]);

        Assert.IsType<ProfileAvatarSaveResult.Invalid>(notAnImage);
        Assert.IsType<ProfileAvatarSaveResult.Invalid>(empty);
        Assert.IsType<ProfileAvatarSaveResult.TooLarge>(tooLarge);
        Assert.Equal(1, objectStore.ObjectCount);
        Assert.True(await objectStore.ExistsAsync(
            ObjectStoreProfileAvatarStore.StorageContainer,
            $"{_employee:D}.png",
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Open_is_null_when_nothing_was_saved()
    {
        Assert.Null(await Store(out _).OpenAsync(_employee, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Detection_looks_at_the_bytes_not_at_any_claimed_type()
    {
        Assert.False(ProfileAvatarPolicy.TryDetectExtension("GIF89a......"u8, out _));
        Assert.False(ProfileAvatarPolicy.TryDetectExtension("RIFF....WAVE"u8, out _));
        Assert.False(ProfileAvatarPolicy.TryDetectExtension([0x89, 0x50], out _));
    }

    private sealed class InMemoryFileObjectStore : IFileObjectStore
    {
        private readonly Dictionary<(string Container, string Key), byte[]> _files = [];

        public string ContainerName => "internal-files";

        public int ObjectCount => _files.Count;

        public async Task UploadAsync(
            string containerName,
            string blobKey,
            Stream content,
            string contentType,
            long sizeBytes,
            string sha256Hash,
            CancellationToken cancellationToken)
        {
            _ = contentType;
            _ = sizeBytes;
            _ = sha256Hash;
            using var destination = new MemoryStream();
            await content.CopyToAsync(destination, cancellationToken);
            _files[(containerName, blobKey)] = destination.ToArray();
        }

        public Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken) =>
            Task.FromResult(_files.ContainsKey((containerName, blobKey)));

        public Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken)
        {
            if (!_files.TryGetValue((containerName, blobKey), out var content))
            {
                throw new FileStorageNotFoundException();
            }

            return Task.FromResult<Stream>(new MemoryStream(content, writable: false));
        }

        public Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
        {
            _files.Remove((containerName, blobKey));
            return Task.CompletedTask;
        }
    }
}
