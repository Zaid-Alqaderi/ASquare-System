using A.Square.InternalSystem.Authorization;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal sealed class StaffDirectoryChatParticipantDirectory(IStaffDirectory directory)
    : IChatParticipantDirectory
{
    public async ValueTask<ChatParticipantSnapshot?> FindActiveAsync(
        ChatParticipant participant,
        CancellationToken cancellationToken = default)
    {
        var entry = await directory.FindActiveAsync(participant.EmployeeId, cancellationToken);
        return entry is null
            ? null
            : new ChatParticipantSnapshot(participant, entry.DisplayName);
    }
}
