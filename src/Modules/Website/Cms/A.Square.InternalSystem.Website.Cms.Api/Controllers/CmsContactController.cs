using A.Square.InternalSystem.Website.Cms.Api.Contracts;
using A.Square.InternalSystem.Website.Cms.Application.Contact;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Website.Cms.Api.Controllers;

[Authorize]
[ServiceFilter(typeof(CmsContentAuthorizationFilter))]
[ApiController]
[Route("api/v1/cms/contact")]
public sealed class CmsContactController(
    IGetOrCreateContactDraft getOrCreateContactDraft,
    IUpdateContactSectionField updateContactSectionField,
    IPublishContact publishContact,
    IListContactChannels listContactChannels,
    IGetOrCreateContactChannelDraft getOrCreateContactChannelDraft,
    IUpdateContactChannelField updateContactChannelField,
    IPublishContactChannel publishContactChannel) : ControllerBase
{
    [HttpGet("draft")]
    public async Task<IActionResult> GetOrCreateDraftAsync(CancellationToken cancellationToken) =>
        CmsActionResults.From(await getOrCreateContactDraft.ExecuteAsync(cancellationToken));

    [HttpPatch("sections/{sectionKind}")]
    public async Task<IActionResult> UpdateSectionFieldAsync(
        string sectionKind,
        [FromBody] CmsFieldUpdateRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await updateContactSectionField.ExecuteAsync(
                new UpdateContactSectionFieldCommand(
                    sectionKind,
                    request.Field,
                    request.Value,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion),
                cancellationToken));

    [HttpPost("publish")]
    public async Task<IActionResult> PublishAsync(
        [FromBody] CmsPublishRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await publishContact.ExecuteAsync(
                new PublishContactCommand(request.DraftRevisionId, request.ExpectedRowVersion),
                cancellationToken));

    [HttpGet("channels")]
    public async Task<IActionResult> ListChannelsAsync(CancellationToken cancellationToken) =>
        CmsActionResults.From(await listContactChannels.ExecuteAsync(cancellationToken));

    [HttpGet("channels/{channelId:guid}/draft")]
    public async Task<IActionResult> GetOrCreateChannelDraftAsync(
        Guid channelId,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(await getOrCreateContactChannelDraft.ExecuteAsync(channelId, cancellationToken));

    [HttpPatch("channels/{channelId:guid}")]
    public async Task<IActionResult> UpdateChannelFieldAsync(
        Guid channelId,
        [FromBody] CmsFieldUpdateRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await updateContactChannelField.ExecuteAsync(
                new UpdateContactChannelFieldCommand(
                    channelId,
                    request.Field,
                    request.Value,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion),
                cancellationToken));

    [HttpPost("channels/{channelId:guid}/publish")]
    public async Task<IActionResult> PublishChannelAsync(
        Guid channelId,
        [FromBody] CmsPublishRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await publishContactChannel.ExecuteAsync(
                new PublishContactChannelCommand(
                    channelId,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion),
                cancellationToken));
}
