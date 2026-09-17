using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Modules.Chat.Domain;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

internal sealed class StaffDirectoryChatParticipantDirectory(IStaffDirectory directory)
    : IChatParticipantDirectory
{
    public async ValueTask<ChatParticipantSnapshot?> FindActiveAsync(
        ChatParticipant participant,
        CancellationToken cancellationToken = default)
    {
        var entry = await directory.FindActiveAsync(
            participant.TenantId,
            participant.ObjectId,
            cancellationToken);
        return entry is null
            ? null
            : new ChatParticipantSnapshot(participant, entry.DisplayName);
    }
}
