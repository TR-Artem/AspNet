using System.Collections.Concurrent;

namespace MedCenter.Hubs;

/// <summary>
/// Учёт онлайн-подключений SignalR. Позволяет показать количество
/// пользователей онлайн и обновлять его при connect/disconnect.
/// </summary>
public class PresenceTracker
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _connections = new();

    public int Add(string userId, string connectionId)
    {
        var set = _connections.GetOrAdd(userId, _ => new ConcurrentDictionary<string, byte>());
        set[connectionId] = 1;
        return _connections.Count;
    }

    public int Remove(string userId, string connectionId)
    {
        if (_connections.TryGetValue(userId, out var set))
        {
            set.TryRemove(connectionId, out _);
            if (set.IsEmpty)
            {
                _connections.TryRemove(userId, out _);
            }
        }

        return _connections.Count;
    }

    public int OnlineCount => _connections.Count;
}
