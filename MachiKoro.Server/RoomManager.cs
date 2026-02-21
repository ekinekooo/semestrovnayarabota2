namespace MachiKoro.Server;

public sealed class RoomManager
{
    private readonly Dictionary<string, GameRoom> _rooms = new();
    private readonly object _lock = new();

    public GameRoom CreateRoom(int maxPlayers)
    {
        var id = Guid.NewGuid().ToString("N")[..6];
        var room = new GameRoom(id, maxPlayers, this);
        lock (_lock) _rooms[id] = room;
        return room;
    }

    public GameRoom? GetRoom(string id)
    {
        lock (_lock) return _rooms.TryGetValue(id, out var r) ? r : null;
    }

    internal void RemoveRoom(string id)
    {
        lock (_lock) _rooms.Remove(id);
    }

    public Task LeaveAsync(ClientSession s)
    {
        if (string.IsNullOrWhiteSpace(s.RoomId)) return Task.CompletedTask;
        var room = GetRoom(s.RoomId);
        return room?.LeaveAsync(s) ?? Task.CompletedTask;
    }
}
