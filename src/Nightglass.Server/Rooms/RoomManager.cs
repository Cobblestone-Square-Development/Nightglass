using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace Nightglass.Server.Rooms;

public sealed class RoomManager(TimeProvider time, IOptions<RoomOptions> options)
{
    // No I or O: they're easy to misread on a TV.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const int MaxCreatesPerWindow = 10;
    private static readonly TimeSpan CreateWindow = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, Room> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ConcurrentQueue<DateTimeOffset>> _creates = new();

    public IEnumerable<Room> All => _rooms.Values;

    public Room? Get(string? code) => code is not null && _rooms.TryGetValue(code.Trim(), out var room) ? room : null;

    /// <summary>Create a room with a fresh code, or null if this client has created too many recently.</summary>
    public Room? Create(string clientKey)
    {
        var now = time.GetUtcNow();
        var history = _creates.GetOrAdd(clientKey, _ => new ConcurrentQueue<DateTimeOffset>());
        while (history.TryPeek(out var t) && now - t > CreateWindow) history.TryDequeue(out _);
        if (history.Count >= MaxCreatesPerWindow) return null;
        history.Enqueue(now);

        while (true)
        {
            var code = string.Concat(Enumerable.Range(0, 4).Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]));
            var room = new Room(code, time, options.Value);
            if (_rooms.TryAdd(code, room)) return room;
        }
    }

    /// <summary>Drop rooms nobody has touched for a while.</summary>
    public int Sweep()
    {
        var now = time.GetUtcNow();
        var removed = 0;
        foreach (var (code, room) in _rooms)
            if (now - room.LastActivity > options.Value.IdleExpiry && _rooms.TryRemove(code, out _))
                removed++;
        foreach (var (key, history) in _creates)
            if (history.IsEmpty || (history.TryPeek(out var t) && now - t > CreateWindow && history.Count <= 1))
                _creates.TryRemove(key, out _);
        return removed;
    }
}
