using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed partial class ChatHostEndToEndTests
{
    /// <summary>
    /// <c>Chat:RateLimiting:MaxMessagePayloadBytes</c> defaults to 256 KB - a sensible cap for JSON chat
    /// commands, but far smaller than a real photo. The group/channel picture route is a binary image
    /// upload, not a command, so it must not be classified (and capped) the same way: the operational
    /// limits middleware must let a request up to <see cref="A.Square.InternalSystem.Chat.Application.ChatPicturePolicy.MaxBytes"/>
    /// reach the controller, which then does its own (image-aware) validation.
    /// </summary>
    [Fact]
    public async Task A_group_picture_upload_larger_than_the_default_command_payload_cap_reaches_the_controller()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var chatFactory = CreateChatFactory(relaxedRateLimits: true);
        var (alice, bob, _, _, _) = await PrepareUsersAsync(chatFactory, ct);
        using var http = chatFactory.CreateClient();

        var group = await CallAsync(http, alice, HttpMethod.Post, "group-conversations",
            new { title = "Payload check", initialMembers = new[] { new { employeeId = bob.Id } } }, ct);
        Assert.Equal(HttpStatusCode.Created, group.Status);
        var groupId = group.Body.GetProperty("id").GetGuid();

        const int defaultCommandPayloadCapBytes = 256 * 1024;
        var png = EncodeTestPng(900, 600);
        Assert.True(png.Length > defaultCommandPayloadCapBytes, "The fixture must exceed the command payload cap to prove this case.");

        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/internal/v1/chat/conversations/{groupId}/picture")
        {
            Content = new ByteArrayContent(png),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", alice.Token);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");

        using var response = await http.SendAsync(request, ct);

        Assert.NotEqual(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>
    /// A random-noise PNG: a flat or empty image compresses to a few hundred bytes, which would make a
    /// "big enough to exceed the payload cap" fixture flaky. Per-pixel noise defeats PNG's compression, so
    /// the encoded size reliably scales with the pixel count.
    /// </summary>
    private static byte[] EncodeTestPng(int width, int height)
    {
        using var image = new SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32>(width, height);
        var random = new Random(Seed: 42);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    row[x] = new SixLabors.ImageSharp.PixelFormats.Rgba32(
                        (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
                }
            }
        });
        using var stream = new MemoryStream();
        image.Save(stream, new SixLabors.ImageSharp.Formats.Png.PngEncoder());
        return stream.ToArray();
    }

    /// <summary>
    /// A client that opens a conversation issues several reads at once (conversation list, messages,
    /// replay, staff directory). The per-user operation limiter must not answer 429 to that.
    /// </summary>
    [Fact]
    public async Task A_screen_load_with_parallel_reads_is_not_throttled_by_the_operation_limiter()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var chatFactory = CreateChatFactory(relaxedRateLimits: true);
        var (alice, bob, _, _, _) = await PrepareUsersAsync(chatFactory, ct);
        using var http = chatFactory.CreateClient();
        var direct = await CallAsync(http, alice, HttpMethod.Post, "direct-conversations",
            new { otherParticipant = new { employeeId = bob.Id } }, ct);
        var id = direct.Body.GetProperty("id").GetGuid();

        var statuses = new List<HttpStatusCode>();
        for (var round = 0; round < 10; round++)
        {
            var reads = new[]
            {
                CallAsync(http, alice, HttpMethod.Get, "conversations", null, ct),
                CallAsync(http, alice, HttpMethod.Get, $"conversations/{id}/messages", null, ct),
                CallAsync(http, alice, HttpMethod.Get, $"conversations/{id}/events?afterPosition=0&limit=50", null, ct),
                CallAsync(http, alice, HttpMethod.Get, "conversations", null, ct),
                CallAsync(http, alice, HttpMethod.Get, $"conversations/{id}/messages", null, ct),
            };
            statuses.AddRange((await Task.WhenAll(reads)).Select(r => r.Status));
        }

        var throttled = statuses.Count(status => status == HttpStatusCode.TooManyRequests);
        Assert.True(throttled == 0, $"{throttled} of {statuses.Count} parallel reads were throttled with 429.");
    }

    /// <summary>
    /// Enabling Chat attachments without a usable storage root or scanner must stop the Host at
    /// startup with a message that names the missing setting, never yield a half-working setup.
    /// </summary>
    [Theory]
    [InlineData("FileStorage:RootPath", "", "FileStorage:RootPath")]
    [InlineData("FileStorage:Scanner:Provider", "Development", "FileStorage:Scanner")]
    public void Host_refuses_to_start_when_chat_attachments_are_enabled_without_required_configuration(
        string key,
        string value,
        string expectedMessage)
    {
        var broken = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Chat:Persistence:Enabled", "true");
            builder.UseSetting("Chat:Attachments:MaxBytes", "1048576");
            // Testing allows the Development scanner, so an unrelated startup failure cannot mask the check.
            builder.UseSetting("FileStorage:Scanner:Provider", "Development");
            builder.UseSetting("FileStorage:RootPath", Path.Combine(Path.GetTempPath(), "asq-chat-config-check"));
            // In-memory configuration is added last, so it wins over the factory's own FileStorage:RootPath.
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = value }));
            if (key == "FileStorage:Scanner:Provider")
            {
                // Outside Development/Testing the Development provider must be refused.
                builder.UseEnvironment("Production");
            }
        });

        var failure = Assert.ThrowsAny<Exception>(() => broken.CreateClient());

        Assert.Contains(expectedMessage, failure.ToString(), StringComparison.Ordinal);
    }
}
