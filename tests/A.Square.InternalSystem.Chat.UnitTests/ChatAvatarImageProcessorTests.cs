using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace A.Square.InternalSystem.Chat.UnitTests;

public sealed class ChatAvatarImageProcessorTests
{
    [Fact]
    public async Task Valid_jpeg_is_standardized_to_512x512_webp()
    {
        var processor = CreateProcessor();
        var jpeg = EncodeJpeg(CreateImage(900, 900));

        var result = await processor.ProcessAsync(jpeg, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("image/webp", result.Output!.ContentType);
        AssertDimensions(result.Output.Content, 512, 512);
    }

    [Fact]
    public async Task Valid_png_is_standardized_to_webp()
    {
        var processor = CreateProcessor();
        var png = EncodePng(CreateImage(300, 300));

        var result = await processor.ProcessAsync(png, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("image/webp", result.Output!.ContentType);
        AssertDimensions(result.Output.Content, 300, 300);
    }

    [Fact]
    public async Task Valid_webp_is_reencoded_as_webp()
    {
        var processor = CreateProcessor();
        var webp = EncodeWebp(CreateImage(200, 200));

        var result = await processor.ProcessAsync(webp, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("image/webp", result.Output!.ContentType);
        AssertDimensions(result.Output.Content, 200, 200);
    }

    [Fact]
    public async Task Large_image_is_resized_down_to_the_configured_maximum()
    {
        var processor = CreateProcessor();
        var jpeg = EncodeJpeg(CreateImage(4000, 4000));

        var result = await processor.ProcessAsync(jpeg, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        AssertDimensions(result.Output!.Content, 512, 512);
    }

    [Fact]
    public async Task Small_image_is_not_upscaled()
    {
        var processor = CreateProcessor();
        var png = EncodePng(CreateImage(40, 40));

        var result = await processor.ProcessAsync(png, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        AssertDimensions(result.Output!.Content, 40, 40);
    }

    [Fact]
    public async Task Non_square_image_is_cropped_to_a_centered_square()
    {
        var processor = CreateProcessor();
        var jpeg = EncodeJpeg(CreateImage(800, 400));

        var result = await processor.ProcessAsync(jpeg, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        // Cropped to the shorter side (400), then it already fits under the 512 maximum: no further resize.
        AssertDimensions(result.Output!.Content, 400, 400);
    }

    [Fact]
    public async Task Corrupt_image_content_is_rejected()
    {
        var processor = CreateProcessor();
        // A real PNG signature followed by a truncated, unparsable body.
        byte[] truncatedPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

        var result = await processor.ProcessAsync(truncatedPng, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(ChatAvatarProcessingError.Corrupt, result.Error);
    }

    [Fact]
    public async Task Non_image_content_is_rejected_regardless_of_any_claimed_extension_or_type()
    {
        var processor = CreateProcessor();
        // The processor only ever sees bytes: no file name or declared content type reaches it.
        var notAnImage = "#!/bin/sh\necho not an image\n"u8.ToArray();

        var result = await processor.ProcessAsync(notAnImage, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(ChatAvatarProcessingError.UnsupportedFormat, result.Error);
    }

    [Fact]
    public async Task Empty_content_is_rejected()
    {
        var processor = CreateProcessor();

        var result = await processor.ProcessAsync([], TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(ChatAvatarProcessingError.TooLarge, result.Error);
    }

    [Fact]
    public async Task Oversized_upload_is_rejected_before_decoding()
    {
        var processor = CreateProcessor(new ChatAvatarProcessingOptions { MaxUploadBytes = 1024 });
        // Random per-pixel noise defeats PNG's compression, so the encoded size reliably exceeds the limit
        // (a flat-color image can compress to a few hundred bytes and would flake this assertion).
        var png = EncodePng(CreateNoisyImage(300, 300));
        Assert.True(png.Length > 1024);

        var result = await processor.ProcessAsync(png, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(ChatAvatarProcessingError.TooLarge, result.Error);
    }

    [Fact]
    public async Task Extreme_declared_dimensions_are_rejected_before_the_pixel_buffer_is_allocated()
    {
        var processor = CreateProcessor();
        var hugePng = EncodePngHeaderOnly(width: 60_000, height: 60_000);

        var result = await processor.ProcessAsync(hugePng, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(ChatAvatarProcessingError.UnsupportedFormat, result.Error);
    }

    [Fact]
    public async Task Output_dimensions_never_exceed_a_custom_configured_maximum()
    {
        var processor = CreateProcessor(new ChatAvatarProcessingOptions { MaxDimensionPixels = 128 });
        var jpeg = EncodeJpeg(CreateImage(900, 900));

        var result = await processor.ProcessAsync(jpeg, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        AssertDimensions(result.Output!.Content, 128, 128);
    }

    private static ImageSharpChatAvatarImageProcessor CreateProcessor(ChatAvatarProcessingOptions? options = null) =>
        new(Options.Create(options ?? new ChatAvatarProcessingOptions()), NullLogger<ImageSharpChatAvatarImageProcessor>.Instance);

    private static Image<Rgba32> CreateImage(int width, int height)
    {
        var image = new Image<Rgba32>(width, height);
        image.Mutate(context => context.BackgroundColor(Color.CornflowerBlue));
        return image;
    }

    private static Image<Rgba32> CreateNoisyImage(int width, int height)
    {
        var image = new Image<Rgba32>(width, height);
        var random = new Random(Seed: 42);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    row[x] = new Rgba32((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
                }
            }
        });
        return image;
    }

    private static byte[] EncodeJpeg(Image<Rgba32> image)
    {
        using (image)
        {
            using var stream = new MemoryStream();
            image.Save(stream, new JpegEncoder());
            return stream.ToArray();
        }
    }

    private static byte[] EncodePng(Image<Rgba32> image)
    {
        using (image)
        {
            using var stream = new MemoryStream();
            image.Save(stream, new PngEncoder());
            return stream.ToArray();
        }
    }

    private static byte[] EncodeWebp(Image<Rgba32> image)
    {
        using (image)
        {
            using var stream = new MemoryStream();
            image.Save(stream, new WebpEncoder());
            return stream.ToArray();
        }
    }

    /// <summary>
    /// A syntactically valid PNG signature + IHDR chunk declaring huge dimensions, with no further chunks.
    /// Enough for <c>Image.Identify</c> to read the declared size without needing (or allocating) real pixel data.
    /// </summary>
    private static byte[] EncodePngHeaderOnly(int width, int height)
    {
        using var stream = new MemoryStream();
        stream.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        Span<byte> ihdr = stackalloc byte[13];
        WriteBigEndian(ihdr[..4], width);
        WriteBigEndian(ihdr[4..8], height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // color type: RGBA
        ihdr[10] = 0; // compression
        ihdr[11] = 0; // filter
        ihdr[12] = 0; // interlace

        WriteChunk(stream, "IHDR"u8, ihdr);
        return stream.ToArray();
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        WriteBigEndian(length, data.Length);
        stream.Write(length);
        stream.Write(type);
        stream.Write(data);

        // ImageSharp validates the chunk CRC even when only identifying dimensions, so it must be correct.
        Span<byte> crc = stackalloc byte[4];
        WriteBigEndian(crc, (int)Crc32(type, data));
        stream.Write(crc);
    }

    private static void WriteBigEndian(Span<byte> destination, int value)
    {
        destination[0] = (byte)(value >> 24);
        destination[1] = (byte)(value >> 16);
        destination[2] = (byte)(value >> 8);
        destination[3] = (byte)value;
    }

    private static uint Crc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        var table = Crc32Table.Value;
        var crc = 0xFFFFFFFFu;
        foreach (var b in type)
        {
            crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        foreach (var b in data)
        {
            crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }

    private static readonly Lazy<uint[]> Crc32Table = new(() =>
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    });

    private static void AssertDimensions(byte[] webpContent, int expectedWidth, int expectedHeight)
    {
        var info = Image.Identify(webpContent);
        Assert.Equal(expectedWidth, info.Width);
        Assert.Equal(expectedHeight, info.Height);
    }
}
