using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.WebsiteIntegration;

public enum WebsiteApiOutcome
{
    Success,
    NotFound,
    Validation,
    Conflict,
    Forbidden,
    Unavailable,
    Unexpected,
}

public sealed record WebsiteApiResponse<T>(T? Value, WebsiteApiOutcome Outcome, string? ErrorCode);
internal sealed record WebsiteApiStreamResponse(Stream? Content, string? FileName, string? ContentType, long Length, WebsiteApiOutcome Outcome, string? ErrorCode);

internal sealed record WebsiteApiActor(
    Guid? TenantId,
    Guid? ObjectId,
    string? Subject,
    string? DisplayName,
    string? CorrelationId,
    string? BusinessRole = null,
    IReadOnlyCollection<Guid>? DepartmentIds = null,
    bool IsAdministrationCommitteeMember = false,
    IReadOnlyCollection<WebsiteApiActorScope>? WorkflowScopes = null);

internal sealed record WebsiteApiActorScope(string ApplicationRole, Guid DepartmentId, Guid ScopeGroupId);

internal sealed class WebsiteApiTransport(
    HttpClient httpClient,
    IWebsiteApiRequestAuthenticator authenticator,
    IOptions<WebsiteApiOptions> options)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private bool ManagementEnabled => options.Value.ManagementEnabled;

    public Task<WebsiteApiResponse<T>> GetAsync<T>(string path, CancellationToken cancellationToken) =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Get, path), null, cancellationToken);

    public Task<WebsiteApiResponse<T>> GetPublicAsync<T>(
        string path,
        CancellationToken cancellationToken) =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Get, path), null, cancellationToken, requireAuthentication: false);

    public Task<WebsiteApiResponse<T>> GetAsync<T>(
        string path,
        WebsiteApiActor actor,
        CancellationToken cancellationToken) =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Get, path), actor, cancellationToken);

    public Task<WebsiteApiResponse<T>> SendAsync<T>(
        HttpMethod method,
        string path,
        object body,
        WebsiteApiActor actor,
        CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(method, path)
        {
            Content = JsonContent.Create(body, options: JsonOptions),
        };
        return SendAsync<T>(request, actor, cancellationToken);
    }

    public async Task<WebsiteApiStreamResponse> GetStreamAsync(
        string path,
        WebsiteApiActor actor,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (!ManagementEnabled)
        {
            return new(null, null, null, 0, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-MANAGEMENT-NOT-APPROVED");
        }

        if (!HasSafeBaseAddress(httpClient.BaseAddress))
        {
            return new(null, null, null, 0, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-API-NOT-CONFIGURED");
        }

        AddActorHeaders(request, actor);
        if (!await authenticator.AuthenticateAsync(request, cancellationToken))
        {
            return new(null, null, null, 0, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-API-AUTH-UNAVAILABLE");
        }

        HttpResponseMessage? response = null;
        try
        {
            response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var errorCode = await ReadErrorCodeAsync(response, cancellationToken);
                var statusCode = response.StatusCode;
                response.Dispose();
                response = null;
                return new(null, null, null, 0, MapOutcome(statusCode), errorCode);
            }

            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
            return new(new ResponseBodyStream(stream, response), fileName, response.Content.Headers.ContentType?.MediaType, response.Content.Headers.ContentLength ?? 0, WebsiteApiOutcome.Success, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            response?.Dispose();
            return new(null, null, null, 0, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-API-TIMEOUT");
        }
        catch (HttpRequestException)
        {
            response?.Dispose();
            return new(null, null, null, 0, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-API-UNAVAILABLE");
        }
        catch
        {
            response?.Dispose();
            throw;
        }
    }

    private async Task<WebsiteApiResponse<T>> SendAsync<T>(
        HttpRequestMessage request,
        WebsiteApiActor? actor,
        CancellationToken cancellationToken,
        bool requireAuthentication = true)
    {
        using (request)
        {
            if (!HasSafeBaseAddress(httpClient.BaseAddress))
            {
                return new(default, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-API-NOT-CONFIGURED");
            }

            if (actor is not null)
            {
                if (!ManagementEnabled)
                {
                    return new(default, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-MANAGEMENT-NOT-APPROVED");
                }

                AddActorHeaders(request, actor);
            }

            if (requireAuthentication && !await authenticator.AuthenticateAsync(request, cancellationToken))
            {
                return new(default, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-API-AUTH-UNAVAILABLE");
            }

            try
            {
                using var response = await httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
                    return value is null
                        ? new(default, WebsiteApiOutcome.Unexpected, "ASQ-WEBSITE-API-INVALID-RESPONSE")
                        : new(value, WebsiteApiOutcome.Success, null);
                }

                var errorCode = await ReadErrorCodeAsync(response, cancellationToken);
                return new(default, MapOutcome(response.StatusCode), errorCode);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new(default, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-API-TIMEOUT");
            }
            catch (HttpRequestException)
            {
                return new(default, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-API-UNAVAILABLE");
            }
            catch (InvalidOperationException)
            {
                return new(default, WebsiteApiOutcome.Unavailable, "ASQ-WEBSITE-API-NOT-CONFIGURED");
            }
            catch (JsonException)
            {
                return new(default, WebsiteApiOutcome.Unexpected, "ASQ-WEBSITE-API-INVALID-RESPONSE");
            }
        }
    }

    private static void AddActorHeaders(HttpRequestMessage request, WebsiteApiActor actor)
    {
        AddHeader(request, "X-ASQ-Actor-Tenant-Id", actor.TenantId?.ToString("D"));
        AddHeader(request, "X-ASQ-Actor-Object-Id", actor.ObjectId?.ToString("D"));
        AddHeader(request, "X-ASQ-Actor-Subject", actor.Subject);
        AddHeader(request, "X-ASQ-Actor-Display-Name", actor.DisplayName);
        AddHeader(request, "X-ASQ-Actor-Business-Role", actor.BusinessRole);
        AddHeader(request, "X-ASQ-Actor-Departments", actor.DepartmentIds is null ? null : string.Join(',', actor.DepartmentIds));
        AddHeader(request, "X-ASQ-Actor-Committee", actor.IsAdministrationCommitteeMember ? "true" : null);
        AddHeader(request, "X-ASQ-Actor-Workflow-Scopes", actor.WorkflowScopes is null ? null : string.Join(';', actor.WorkflowScopes.Select(scope => $"{scope.ApplicationRole}|{scope.DepartmentId:D}|{scope.ScopeGroupId:D}")));
        AddHeader(request, "X-Correlation-ID", actor.CorrelationId);
    }

    private static void AddHeader(HttpRequestMessage request, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            value.Length <= 256 &&
            !value.Contains('\r', StringComparison.Ordinal) &&
            !value.Contains('\n', StringComparison.Ordinal))
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }
    }

    private static bool HasSafeBaseAddress(Uri? baseAddress) =>
        WebsiteApiOptions.IsSafeBaseUrl(baseAddress?.ToString());

    private static WebsiteApiOutcome MapOutcome(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => WebsiteApiOutcome.Validation,
        HttpStatusCode.NotFound => WebsiteApiOutcome.NotFound,
        HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed => WebsiteApiOutcome.Conflict,
        HttpStatusCode.Unauthorized or HttpStatusCode.RequestTimeout or
            HttpStatusCode.TooManyRequests or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or
            HttpStatusCode.GatewayTimeout => WebsiteApiOutcome.Unavailable,
        HttpStatusCode.Forbidden => WebsiteApiOutcome.Forbidden,
        _ => WebsiteApiOutcome.Unexpected,
    };

    private static async Task<string> ReadErrorCodeAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (document.RootElement.TryGetProperty("errorCode", out var errorCode) &&
                errorCode.ValueKind == JsonValueKind.String)
            {
                return errorCode.GetString() ?? "ASQ-WEBSITE-API-ERROR";
            }

            if (document.RootElement.TryGetProperty("title", out var title) &&
                title.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(title.GetString()))
            {
                return title.GetString()!;
            }
        }
        catch (JsonException)
        {
            // Remote error bodies are untrusted; use the stable fallback below.
        }

        return "ASQ-WEBSITE-API-ERROR";
    }

    private sealed class ResponseBodyStream(Stream inner, HttpResponseMessage response) : Stream
    {
        protected override void Dispose(bool disposing) { if (disposing) { inner.Dispose(); response.Dispose(); } base.Dispose(disposing); }
        public override async ValueTask DisposeAsync() { await inner.DisposeAsync(); response.Dispose(); GC.SuppressFinalize(this); }
        public override bool CanRead => inner.CanRead; public override bool CanSeek => inner.CanSeek; public override bool CanWrite => false; public override long Length => inner.Length; public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush(); public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken); public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count); public override int Read(Span<byte> buffer) => inner.Read(buffer); public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => inner.ReadAsync(buffer, offset, count, cancellationToken); public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken); public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin); public override void SetLength(long value) => inner.SetLength(value); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException(); public override void Write(ReadOnlySpan<byte> buffer) => throw new NotSupportedException(); public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => throw new NotSupportedException(); public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
