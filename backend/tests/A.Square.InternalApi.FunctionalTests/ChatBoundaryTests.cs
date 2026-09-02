using System.Net;
using System.Net.Http.Headers;
using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Modules.Chat.Domain;
using A.Square.InternalApi.Authorization;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
    public async Task Chat_missing_conversation_is_not_found_after_authentication()
    {
        using var configuredFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IChatRepository>();
                services.AddSingleton<IChatRepository, NotFoundChatRepository>();
            }));
        using var client = configuredFactory.CreateClient();
        AddActorHeaders(client);

        using var response = await client.GetAsync(
            $"/api/internal/v1/chat/conversations/{ConversationId:D}/messages");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("ASQ-CHAT-CONVERSATION-NOT-FOUND", await response.Content.ReadAsStringAsync());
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
        AddActorHeaders(client);
        return client;
    }

    private static void AddActorHeaders(HttpClient client)
    {
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, "chat-test-actor");
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.TenantHeader, TenantId.ToString("D"));
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.ObjectHeader, ObjectId.ToString("D"));
        client.DefaultRequestHeaders.Add(
            TestInternalAuthenticationHandler.BusinessRoleHeader,
            BusinessRole.Employee.ToString());
    }

    private sealed class NotFoundChatRepository : IChatRepository
    {
        public Task<ChatOperationResult<ChatConversationDto>> FindDirectAsync(
            ChatParticipant first,
            ChatParticipant second,
            CancellationToken cancellationToken) => NotFound<ChatConversationDto>();

        public Task<ChatOperationResult<IReadOnlyList<ChatConversationDto>>> ListForMemberAsync(
            ChatActor actor,
            CancellationToken cancellationToken) => NotFound<IReadOnlyList<ChatConversationDto>>();

        public Task<ChatOperationResult<ChatConversationDto>> CreateDirectAsync(
            ChatActor actor,
            ChatParticipant other,
            CancellationToken cancellationToken) => NotFound<ChatConversationDto>();

        public Task<ChatOperationResult<ChatConversationDto>> CreateGroupAsync(
            ChatActor actor,
            CreateGroupConversationCommand command,
            CancellationToken cancellationToken) => NotFound<ChatConversationDto>();

        public Task<ChatOperationResult<ChatMessageDto>> SendAsync(
            ChatActor actor,
            Guid conversationId,
            SendChatMessageCommand command,
            CancellationToken cancellationToken) => NotFound<ChatMessageDto>();

        public Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(
            ChatActor actor,
            Guid conversationId,
            long? beforeSequence,
            int limit,
            CancellationToken cancellationToken) => NotFound<IReadOnlyList<ChatMessageDto>>();

        public Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(
            ChatActor actor,
            Guid conversationId,
            long? beforeSequence,
            long? afterSequence,
            int limit,
            CancellationToken cancellationToken) => NotFound<IReadOnlyList<ChatMessageDto>>();

        public Task<ChatOperationResult<bool>> AddMemberAsync(
            ChatActor actor,
            Guid conversationId,
            AddChatMemberCommand command,
            CancellationToken cancellationToken) => NotFound<bool>();

        public Task<ChatOperationResult<bool>> RemoveMemberAsync(
            ChatActor actor,
            Guid conversationId,
            ChatParticipant member,
            CancellationToken cancellationToken) => NotFound<bool>();

        public Task<ChatOperationResult<bool>> TransferOwnershipAsync(
            ChatActor actor,
            Guid conversationId,
            TransferChatOwnershipCommand command,
            CancellationToken cancellationToken) => NotFound<bool>();

        public Task<ChatOperationResult<ChatMessageDto>> EditAsync(
            ChatActor actor,
            Guid conversationId,
            Guid messageId,
            EditChatMessageCommand command,
            CancellationToken cancellationToken) => NotFound<ChatMessageDto>();

        public Task<ChatOperationResult<bool>> DeleteAsync(
            ChatActor actor,
            Guid conversationId,
            Guid messageId,
            long expectedVersion,
            CancellationToken cancellationToken) => NotFound<bool>();

        public Task<ChatOperationResult<bool>> MarkReadAsync(
            ChatActor actor,
            Guid conversationId,
            MarkChatReadCommand command,
            CancellationToken cancellationToken) => NotFound<bool>();

        private static Task<ChatOperationResult<T>> NotFound<T>() =>
            Task.FromResult(ChatOperationResult<T>.Failure(
                ChatOperationStatus.NotFound,
                "ASQ-CHAT-CONVERSATION-NOT-FOUND"));
    }
}
