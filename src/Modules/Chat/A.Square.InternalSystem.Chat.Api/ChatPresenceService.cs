using System.Collections.Concurrent;
using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Chat.Api;

/// <summary>
/// Who has at least one open chat connection. In memory and per server instance: it is rebuilt by reconnecting
/// clients, so nothing is stored. A person with several tabs or devices is online until the last connection closes.
/// </summary>
public sealed class ChatPresenceTracker
{
    private readonly ConcurrentDictionary<Guid, int> _connections = new();

    /// <summary>True when this is the person's first connection (they just came online).</summary>
    public bool Connected(Guid employeeId)
    {
        var count = _connections.AddOrUpdate(employeeId, 1, static (_, current) => current + 1);
        return count == 1;
    }

    /// <summary>True when that was the person's last connection (they just went offline).</summary>
    public bool Disconnected(Guid employeeId)
    {
        while (true)
        {
            if (!_connections.TryGetValue(employeeId, out var current))
            {
                return false;
            }

            if (current <= 1)
            {
                if (_connections.TryRemove(new KeyValuePair<Guid, int>(employeeId, current)))
                {
                    return true;
                }
            }
            else if (_connections.TryUpdate(employeeId, current - 1, current))
            {
                return false;
            }
        }
    }

    public bool IsOnline(Guid employeeId) => _connections.ContainsKey(employeeId);
}

/// <summary>Presence for the chat hub: tells the people who share a chat when someone comes or goes, and answers "who is online".</summary>
public sealed class ChatPresenceService(
    ChatPresenceTracker tracker,
    IChatPresencePeers peers,
    IHubContext<ChatHub> hub,
    ILogger<ChatPresenceService> logger)
{
    public const string EventName = "chatPresence";

    public async Task ConnectedAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        if (tracker.Connected(employeeId))
        {
            await BroadcastAsync(employeeId, isOnline: true, cancellationToken);
        }
    }

    public async Task DisconnectedAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        if (tracker.Disconnected(employeeId))
        {
            await BroadcastAsync(employeeId, isOnline: false, cancellationToken);
        }
    }

    /// <summary>Which of the caller's chat partners are online right now (only people who share a chat with the caller).</summary>
    public async Task<IReadOnlyList<Guid>> OnlinePeersAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        var list = await peers.ListPeerEmployeeIdsAsync(employeeId, cancellationToken);
        return list.Where(tracker.IsOnline).ToArray();
    }

    private async Task BroadcastAsync(Guid employeeId, bool isOnline, CancellationToken cancellationToken)
    {
        try
        {
            var groups = (await peers.ListPeerEmployeeIdsAsync(employeeId, cancellationToken))
                .Select(ChatRequestIdentity.UserGroup)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (groups.Length == 0)
            {
                return;
            }

            await hub.Clients.Groups(groups).SendAsync(
                EventName,
                new ChatPresenceEvent(employeeId, isOnline, DateTimeOffset.UtcNow),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Chat presence fan-out failed with {FailureType}.", exception.GetType().Name);
        }
    }
}
