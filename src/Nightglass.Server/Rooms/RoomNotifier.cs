using Microsoft.AspNetCore.SignalR;
using Nightglass.Contracts;
using Nightglass.Server.Hubs;

namespace Nightglass.Server.Rooms;

/// <summary>Pushes every connected client its own view of a room. Views are built under the room lock and sent outside it.</summary>
public sealed class RoomNotifier(IHubContext<GameHub, IGameClient> hub, RoomManager rooms, ScreenRegistry screens, ILogger<RoomNotifier> log)
{
    /// <summary>Re-point TVs at their owner's room and send them the new state.</summary>
    public async Task MoveScreensAsync(IReadOnlyList<ScreenRegistry.Move> moves)
    {
        var touched = new HashSet<Room>();
        foreach (var move in moves)
        {
            if (rooms.Get(move.From) is { } from) { from.Disconnect(move.Connection); touched.Add(from); }
            if (rooms.Get(move.To) is { } to) { to.WatchTable(move.Connection); touched.Add(to); }
        }
        // Each TV learns its new room before that room's view arrives.
        await Task.WhenAll(moves.Select(m => hub.Clients.Client(m.Connection).Screen(m.View)));
        await Task.WhenAll(touched.Select(PushAsync));
    }

    public Task PushAsync(Room room) => SendAsync(room, room.TakeSnapshot());

    /// <summary>Push only this player's view, for a change nobody else can see.</summary>
    public Task PushToAsync(Room room, string playerId) => SendAsync(room, room.SnapshotFor(playerId));

    private async Task SendAsync(Room room, Room.Snapshot snapshot)
    {
        var sends = snapshot.Players.Select(p => hub.Clients.Clients(p.Connections).View(p.View));
        if (snapshot.Table is var (tables, table)) sends = sends.Append(hub.Clients.Clients(tables).Table(table));
        try
        {
            await Task.WhenAll(sends);
        }
        catch (Exception e)
        {
            log.LogWarning(e, "Push to room {Room} failed for some clients", room.Code);
        }
    }

    /// <summary>
    /// Close a room for good: forget its code, send phones home, point paired TVs back to "waiting", and tell any
    /// other table screens the room has closed.
    /// </summary>
    public async Task CloseAsync(Room room, Room.Closure closure, string reason)
    {
        rooms.Remove(room);
        var moves = screens.RoomClosed(room.Code);
        var paired = moves.Select(m => m.Connection).ToHashSet();
        var sends = closure.Phones.Concat(closure.Tables.Where(c => !paired.Contains(c)))
            .Select(c => hub.Clients.Client(c).RoomClosed(reason))
            .Concat(moves.Select(m => hub.Clients.Client(m.Connection).Screen(m.View)));
        try
        {
            await Task.WhenAll(sends);
        }
        catch (Exception e)
        {
            log.LogWarning(e, "Telling clients that room {Room} closed failed for some", room.Code);
        }
    }

    public Task KickAsync(IEnumerable<string> connections, string reason) =>
        Task.WhenAll(connections.Select(c => hub.Clients.Client(c).Kicked(reason)));
}

/// <summary>Drives timers and bots for every room, and sweeps idle rooms.</summary>
public sealed class RoomTicker(RoomManager rooms, RoomNotifier notifier, TimeProvider time) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        var lastSweep = time.GetUtcNow();
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            // Push changed rooms together, so one room's slow clients don't hold up every other room's timers.
            await Task.WhenAll(rooms.All.Where(room => room.Tick()).ToList().Select(notifier.PushAsync));

            if (time.GetUtcNow() - lastSweep > TimeSpan.FromMinutes(1))
            {
                foreach (var expired in rooms.Sweep())
                    await notifier.CloseAsync(expired, expired.Shutdown(), "This room closed after a long time with nobody in it.");
                lastSweep = time.GetUtcNow();
            }
        }
    }
}
