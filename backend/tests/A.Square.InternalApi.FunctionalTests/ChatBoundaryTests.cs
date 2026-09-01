using System.Net;
using System.Net.Http.Headers;
using A.Square.InternalApi.Authorization;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class ChatBoundaryTests(InternalApiWebApplicationFactory factory) :
    IClassFixture<InternalApiWebApplicationFactory>
{
    private static readonly Guid TenantId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid ObjectId = Guid.Parse("40000000-0000-0000-0000-000000000001");
    private static readonly Guid ConversationId = Guid.Parse("50000000-0000-0000-0000-000000000001");
    private static readonly Guid AttachmentId = Guid.Parse("60000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task Chat_rest_is_challenged_before_dependency_resolution()
    {
        using var response = await factory.CreateClient().GetAsync("/api/internal/v1/chat/conversations");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Chat_rest_fails_closed_when_internal_persistence_is_not_configured()
    {
        using var client = CreateActorClient();
        using var response = await client.GetAsync("/api/internal/v1/chat/conversations");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("ASQ-CHAT-PERSISTENCE-UNAVAILABLE", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Attachment_upload_does_not_pretend_to_accept_bytes_without_file_gateway()
    {
        using var client = CreateActorClient();
        using var content = new ByteArrayContent([1, 2, 3]);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

        using var response = await client.PostAsync(
            $"/api/internal/v1/chat/conversations/{ConversationId:D}/attachments",
            content);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("ASQ-CHAT-ATTACHMENTS-UNAVAILABLE", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Attachment_download_requires_authentication_and_fails_closed()
    {
        using var anonymous = await factory.CreateClient().GetAsync(
            $"/api/internal/v1/chat/conversations/{ConversationId:D}/attachments/{AttachmentId:D}");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var client = CreateActorClient();
        using var response = await client.GetAsync(
            $"/api/internal/v1/chat/conversations/{ConversationId:D}/attachments/{AttachmentId:D}");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task SignalR_chat_hub_is_not_an_anonymous_boundary()
    {
        using var response = await factory.CreateClient().GetAsync("/hubs/chat");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private HttpClient CreateActorClient()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, "chat-test-actor");
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.TenantHeader, TenantId.ToString("D"));
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.ObjectHeader, ObjectId.ToString("D"));
        client.DefaultRequestHeaders.Add(
            TestInternalAuthenticationHandler.BusinessRoleHeader,
            BusinessRole.Employee.ToString());
        return client;
    }
}
