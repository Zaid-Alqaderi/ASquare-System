using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed partial class ChatHostEndToEndTests
{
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
