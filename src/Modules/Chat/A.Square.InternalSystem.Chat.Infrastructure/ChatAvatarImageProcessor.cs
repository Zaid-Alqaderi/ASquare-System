using A.Square.InternalSystem.Chat.Application;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace A.Square.InternalSystem.Chat.Infrastructure;

/// <summary>Configuration for <see cref="ImageSharpChatAvatarImageProcessor"/>. Bound from "Chat:AvatarProcessing".</summary>
public sealed class ChatAvatarProcessingOptions
{
    public int MaxDimensionPixels { get; set; } = 512;

    public int WebPQuality { get; set; } = 80;

    public long MaxUploadBytes { get; set; } = ChatPicturePolicy.MaxBytes;

    internal bool IsUsable =>
        MaxDimensionPixels is > 0 and <= 4096
        && WebPQuality is > 0 and <= 100
        && MaxUploadBytes is > 0 and <= ChatPicturePolicy.MaxBytes;
}

/// <summary>
/// Standardizes avatar/group-picture uploads with ImageSharp. The backend is authoritative: the upload is
/// decoded only with the formats this processor advertises support for (PNG, JPEG, WebP), matched against
/// actual content rather than a declared content type or file extension. A cheap dimension check runs before
/// the full pixel buffer is allocated, so a small file that decompresses into a huge image ("decompression
/// bomb") is rejected before it can exhaust memory. Every accepted upload is cropped to a centered square,
/// resized down to (never up past) the configured maximum, and re-encoded as WebP - the original bytes are
/// never stored.
/// </summary>
internal sealed class ImageSharpChatAvatarImageProcessor(
    IOptions<ChatAvatarProcessingOptions> options,
    ILogger<ImageSharpChatAvatarImageProcessor> logger) : IChatAvatarImageProcessor
{
    /// <summary>
    /// Hard ceiling on decoded pixel count (an 8000x8000 image), independent of configuration: the last line
    /// of defense against a file whose declared dimensions would allocate an unreasonable pixel buffer.
    /// </summary>
    private const long MaxDecodedPixels = 64_000_000;

    private static readonly DecoderOptions DecodingOptions = new()
    {
        Configuration = new Configuration(
            new PngConfigurationModule(),
            new JpegConfigurationModule(),
            new WebpConfigurationModule()),
    };

    private ChatAvatarProcessingOptions Settings => options.Value;

    public async Task<ChatAvatarProcessingResult> ProcessAsync(
        byte[] rawContent,
        CancellationToken cancellationToken = default)
    {
        if (rawContent is null || rawContent.Length == 0 || rawContent.Length > Settings.MaxUploadBytes)
        {
            return ChatAvatarProcessingResult.Failure(ChatAvatarProcessingError.TooLarge);
        }

        using var source = new MemoryStream(rawContent, writable: false);
        ImageInfo info;
        try
        {
            info = await Image.IdentifyAsync(DecodingOptions, source, cancellationToken);
        }
        catch (UnknownImageFormatException)
        {
            return ChatAvatarProcessingResult.Failure(ChatAvatarProcessingError.UnsupportedFormat);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (ImageFormatException exception)
        {
            logger.LogInformation("Avatar upload could not be identified: {ExceptionType}.", exception.GetType().Name);
            return ChatAvatarProcessingResult.Failure(ChatAvatarProcessingError.Corrupt);
        }

        if (info.Width <= 0 || info.Height <= 0 || (long)info.Width * info.Height > MaxDecodedPixels)
        {
            return ChatAvatarProcessingResult.Failure(ChatAvatarProcessingError.UnsupportedFormat);
        }

        source.Position = 0;
        try
        {
            using var image = await Image.LoadAsync<Rgba32>(DecodingOptions, source, cancellationToken);

            var squareSize = Math.Min(image.Width, image.Height);
            var cropRectangle = new Rectangle(
                (image.Width - squareSize) / 2,
                (image.Height - squareSize) / 2,
                squareSize,
                squareSize);
            var targetSize = Math.Min(squareSize, Settings.MaxDimensionPixels);

            image.Mutate(context =>
            {
                context.Crop(cropRectangle);
                if (targetSize != squareSize)
                {
                    context.Resize(targetSize, targetSize);
                }
            });

            using var output = new MemoryStream();
            var encoder = new WebpEncoder { Quality = Settings.WebPQuality, FileFormat = WebpFileFormatType.Lossy };
            await image.SaveAsync(output, encoder, cancellationToken);
            return ChatAvatarProcessingResult.Success(new ChatAvatarProcessedImage("image/webp", output.ToArray()));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (ImageFormatException exception)
        {
            logger.LogInformation("Avatar upload could not be decoded: {ExceptionType}.", exception.GetType().Name);
            return ChatAvatarProcessingResult.Failure(ChatAvatarProcessingError.Corrupt);
        }
    }
}
