using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.Profiles.Infrastructure;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Profiles.UnitTests;

public sealed class ProfileAvatarStoreTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8];
    private static readonly byte[] Webp = [.. "RIFF"u8, 9, 9, 9, 9, .. "WEBP"u8, 1, 2];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "asquare-avatars-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _employee = Guid.NewGuid();

    private LocalProfileAvatarStore Store() =>
        new(Options.Create(new FileStorageOptions { ResolvedRootFullPath = _root }));

    private string AvatarDir => Path.Combine(_root, "avatars");

    private static Task<ProfileAvatarSaveResult> Save(LocalProfileAvatarStore store, Guid id, byte[] bytes) =>
        store.SaveAsync(id, new MemoryStream(bytes), TestContext.Current.CancellationToken);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Theory]
    [MemberData(nameof(SupportedImages))]
    public async Task Save_stores_the_image_under_the_employee_id_and_serves_it_back(byte[] bytes, string extension, string contentType)
    {
        var store = Store();

        Assert.IsType<ProfileAvatarSaveResult.Success>(await Save(store, _employee, bytes));

        Assert.True(File.Exists(Path.Combine(AvatarDir, $"{_employee:D}.{extension}")));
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
    public async Task Saving_again_overwrites_in_place_and_keeps_no_other_file()
    {
        var store = Store();
        await Save(store, _employee, Png);
        byte[] replacement = [.. Png, 7, 7, 7];

        await Save(store, _employee, replacement);

        var files = Directory.GetFiles(AvatarDir);
        Assert.Single(files);
        Assert.Equal($"{_employee:D}.png", Path.GetFileName(files[0]));
        Assert.Equal(replacement, await File.ReadAllBytesAsync(files[0], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Saving_a_different_format_removes_the_previous_extension()
    {
        var store = Store();
        await Save(store, _employee, Png);

        await Save(store, _employee, Jpeg);

        Assert.Equal([$"{_employee:D}.jpg"], Directory.GetFiles(AvatarDir).Select(Path.GetFileName));
        var avatar = (await store.OpenAsync(_employee, TestContext.Current.CancellationToken))!;
        await using var content = avatar.Content;
        Assert.Equal("image/jpeg", avatar.ContentType);
    }

    [Fact]
    public async Task Another_employees_avatar_is_untouched()
    {
        var store = Store();
        var other = Guid.NewGuid();
        await Save(store, other, Png);

        await Save(store, _employee, Jpeg);

        Assert.True(File.Exists(Path.Combine(AvatarDir, $"{other:D}.png")));
        Assert.Null(await store.OpenAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_rejected_upload_leaves_the_existing_avatar_alone()
    {
        var store = Store();
        await Save(store, _employee, Png);

        var notAnImage = await Save(store, _employee, "<svg onload=alert(1)/>"u8.ToArray());
        var empty = await Save(store, _employee, []);
        var tooLarge = await Save(store, _employee, [.. Png, .. new byte[ProfileAvatarPolicy.MaxBytes]]);

        Assert.IsType<ProfileAvatarSaveResult.Invalid>(notAnImage);
        Assert.IsType<ProfileAvatarSaveResult.Invalid>(empty);
        Assert.IsType<ProfileAvatarSaveResult.TooLarge>(tooLarge);
        Assert.Equal([$"{_employee:D}.png"], Directory.GetFiles(AvatarDir).Select(Path.GetFileName));
        Assert.Equal(Png, await File.ReadAllBytesAsync(Path.Combine(AvatarDir, $"{_employee:D}.png"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Open_is_null_when_nothing_was_saved()
    {
        Assert.Null(await Store().OpenAsync(_employee, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Detection_looks_at_the_bytes_not_at_any_claimed_type()
    {
        Assert.False(ProfileAvatarPolicy.TryDetectExtension("GIF89a......"u8, out _));
        Assert.False(ProfileAvatarPolicy.TryDetectExtension("RIFF....WAVE"u8, out _));
        Assert.False(ProfileAvatarPolicy.TryDetectExtension([0x89, 0x50], out _));
    }
}
