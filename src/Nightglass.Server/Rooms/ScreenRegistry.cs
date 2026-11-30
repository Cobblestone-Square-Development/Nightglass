using System.Security.Cryptography;
using System.Text;
using Nightglass.Contracts;

namespace Nightglass.Server.Rooms;

/// <summary>
/// TVs opened at <c>/tv</c>. An unpaired screen shows a short code; a host's phone pairs with it by entering that code,
/// after which the screen follows whichever room that phone hosts.
/// <para>
/// No accounts: the phone keeps a secret <em>owner key</em>; the screen only ever learns its hash (the
/// <em>owner id</em>) and remembers that, so a pairing survives reloads and server restarts. To unpair, the phone
/// tells the server and then rotates its key, orphaning any screen that was offline at the time.
/// </para>
/// </summary>
public sealed class ScreenRegistry(TimeProvider time)
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);

    private sealed class Screen
    {
        public string? OwnerId;
        public string? PairCode;
        public DateTimeOffset CodeExpires;
        public string? RoomCode;
        public ScreenView View => new(PairCode, OwnerId, RoomCode);
    }

    /// <summary>A screen connection whose room changed: stop watching <paramref name="From"/>, watch <paramref name="To"/>.</summary>
    public sealed record Move(string Connection, ScreenView View, string? From, string? To);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Screen> _screens = [];          // by connection
    private readonly Dictionary<string, string> _currentRoom = [];      // owner id → room code

    public static string OwnerIdFor(string ownerKey) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(ownerKey)))[..22].Replace('+', '-').Replace('/', '_');

    public static bool ValidOwnerKey(string? key) => key is { Length: >= 16 and <= 128 };
    private static bool ValidOwnerId(string? id) => id is { Length: 22 };

    /// <summary>A TV connects, remembering its owner id if it was paired before.</summary>
    public ScreenView Watch(string connection, string? ownerId)
    {
        lock (_lock)
        {
            var screen = new Screen();
            if (ValidOwnerId(ownerId))
            {
                screen.OwnerId = ownerId;
                screen.RoomCode = _currentRoom.GetValueOrDefault(ownerId!);
            }
            else
            {
                IssueCode(screen);
            }
            _screens[connection] = screen;
            return screen.View;
        }
    }

    /// <summary>A phone enters the code a TV shows. Returns the moves to apply, or an error.</summary>
    public (string? Error, IReadOnlyList<Move> Moves) Pair(string code, string ownerKey, string? hostedRoom)
    {
        if (!ValidOwnerKey(ownerKey)) return ("Something's wrong with this phone's key. Reload and try again.", []);
        var now = time.GetUtcNow();
        lock (_lock)
        {
            var (connection, screen) = _screens.FirstOrDefault(s => s.Value.PairCode == code.Trim() && s.Value.CodeExpires > now);
            if (screen is null) return ("No TV is showing that code. Check the screen and try again.", []);
            var ownerId = OwnerIdFor(ownerKey);
            if (hostedRoom is not null) _currentRoom[ownerId] = hostedRoom;
            var from = screen.RoomCode;
            screen.OwnerId = ownerId;
            screen.PairCode = null;
            screen.RoomCode = _currentRoom.GetValueOrDefault(ownerId);
            return (null, [new Move(connection, screen.View, from, screen.RoomCode)]);
        }
    }

    /// <summary>The owner now hosts <paramref name="roomCode"/>: every screen paired to them follows.</summary>
    public IReadOnlyList<Move> Show(string ownerKey, string roomCode)
    {
        var ownerId = OwnerIdFor(ownerKey);
        lock (_lock)
        {
            _currentRoom[ownerId] = roomCode;
            var moves = new List<Move>();
            foreach (var (connection, screen) in _screens)
            {
                if (screen.OwnerId != ownerId || screen.RoomCode == roomCode) continue;
                var from = screen.RoomCode;
                screen.RoomCode = roomCode;
                moves.Add(new Move(connection, screen.View, from, roomCode));
            }
            return moves;
        }
    }

    /// <summary>Forget the owner: their connected screens go back to showing a pairing code.</summary>
    public IReadOnlyList<Move> Unpair(string ownerKey)
    {
        var ownerId = OwnerIdFor(ownerKey);
        lock (_lock)
        {
            _currentRoom.Remove(ownerId);
            var moves = new List<Move>();
            foreach (var (connection, screen) in _screens)
            {
                if (screen.OwnerId != ownerId) continue;
                var from = screen.RoomCode;
                screen.OwnerId = null;
                screen.RoomCode = null;
                IssueCode(screen);
                moves.Add(new Move(connection, screen.View, from, null));
            }
            return moves;
        }
    }

    /// <summary>A room closed: screens showing it go back to "waiting", and owners no longer point at it.</summary>
    public IReadOnlyList<Move> RoomClosed(string roomCode)
    {
        lock (_lock)
        {
            foreach (var owner in _currentRoom.Where(p => p.Value == roomCode).Select(p => p.Key).ToList())
                _currentRoom.Remove(owner);
            var moves = new List<Move>();
            foreach (var (connection, screen) in _screens)
            {
                if (screen.RoomCode != roomCode) continue;
                screen.RoomCode = null;
                moves.Add(new Move(connection, screen.View, roomCode, null));
            }
            return moves;
        }
    }

    /// <summary>A TV disconnects; returns the room it was watching, if any.</summary>
    public string? Disconnect(string connection)
    {
        lock (_lock)
            return _screens.Remove(connection, out var screen) ? screen.RoomCode : null;
    }

    public bool IsScreen(string connection)
    {
        lock (_lock) return _screens.ContainsKey(connection);
    }

    private void IssueCode(Screen screen)
    {
        var now = time.GetUtcNow();
        string code;
        do code = RandomNumberGenerator.GetInt32(10_000).ToString("0000");
        while (_screens.Values.Any(s => s.PairCode == code && s.CodeExpires > now));
        screen.PairCode = code;
        screen.CodeExpires = now + CodeLifetime;
    }
}
