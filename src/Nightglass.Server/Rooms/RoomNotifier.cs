using Microsoft.AspNetCore.SignalR;
using Nightglass.Contracts;
using Nightglass.Server.Hubs;

namespace Nightglass.Server.Rooms;

/// <summary>Pushes every connected client its own view of a room. Views are built under the room lock and sent outside it.</summary>
public sealed class RoomNotifier(IHubContext<GameHub, IGameClient> hub, RoomManager rooms, ILogger<RoomNotifier> log)
{
    /// <summary>Re-point TVs at their owner's room and send them the new state.</summary>
    public async Task MoveScreensAsync(IReadOnlyList<ScreenRegistry.Move> moves)
    {
        var touched = new HashSet<Room>();
        foreach (var move in moves)
        {
            if (rooms.Get(move.From) is { } from) { from.Disconnect(move.Connection); touched.Add(from); }
            if (rooms.Get(move.To) is { } to) { to.WatchTable(move.Connection); touched.Add(to); }
            await hub.Clients.Client(move.Connection).Screen(move.View);
        }
        foreach (var room in touched) await PushAsync(room);
    }

    public async Task PushAsync(Room room)
    {
        var snapshot = room.TakeSnapshot();
        var sends = snapshot.Players.Select(p => hub.Clients.Client(p.Connection).View(p.View))
            .Concat(snapshot.Tables.Select(t => hub.Clients.Client(t.Connection).Table(t.View)));
        try
        {
            await Task.WhenAll(sends);
        }
        catch (Exception e)
        {
            log.LogWarning(e, "Push to room {Room} failed for some clients", room.Code);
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
            foreach (var room in rooms.All)
                if (room.Tick())
                    await notifier.PushAsync(room);

            if (time.GetUtcNow() - lastSweep > TimeSpan.FromMinutes(1))
            {
                rooms.Sweep();
                lastSweep = time.GetUtcNow();
            }
        }
    }
}
