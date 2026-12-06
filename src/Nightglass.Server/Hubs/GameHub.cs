using Microsoft.AspNetCore.SignalR;
using Nightglass.Contracts;
using Nightglass.Engine;
using Nightglass.Server.Rooms;

namespace Nightglass.Server.Hubs;

/// <summary>
/// Thin transport layer: binds a connection to a room + player, forwards calls to <see cref="Room"/>, then pushes
/// fresh views. Methods return null on success or a human-readable error.
/// </summary>
public sealed class GameHub(RoomManager rooms, RoomNotifier notifier, ScreenRegistry screens) : Hub<IGameClient>
{
    private const string RoomKey = "room";
    private const string PlayerKey = "player";
    private const string PairFailsKey = "pairFails";
    private const int MaxPairFails = 8;

    // ── Joining ──────────────────────────────────────────────────────────

    public async Task<JoinResult> CreateRoom(string name)
    {
        var clientKey = Context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var room = rooms.Create(clientKey);
        if (room is null) return JoinResult.Fail("Too many rooms created. Try again in a few minutes.");
        return await Bind(room, room.Join(name, Context.ConnectionId));
    }

    public async Task<JoinResult> JoinRoom(string code, string name)
    {
        if (rooms.Get(code) is not { } room) return JoinResult.Fail("No room with that code.");
        return await Bind(room, room.Join(name, Context.ConnectionId));
    }

    /// <summary>Reconnect with the token stored on the phone.</summary>
    public async Task<JoinResult> Rejoin(string code, string token)
    {
        if (rooms.Get(code) is not { } room) return JoinResult.Fail("That room has closed.");
        return await Bind(room, room.Resume(token, Context.ConnectionId));
    }

    public async Task<string?> WatchTable(string code)
    {
        if (rooms.Get(code) is not { } room) return "No room with that code.";
        room.WatchTable(Context.ConnectionId);
        Context.Items[RoomKey] = room;
        await notifier.PushAsync(room);
        return null;
    }

    // ── TVs ──────────────────────────────────────────────────────────────

    /// <summary>A TV at /tv connects, with the owner id it saved when it was paired (if any).</summary>
    public async Task<ScreenView> WatchScreen(string? ownerId)
    {
        var view = screens.Watch(Context.ConnectionId, ownerId);
        if (rooms.Get(view.RoomCode) is { } room)
        {
            room.WatchTable(Context.ConnectionId);
            await notifier.PushAsync(room);
        }
        return view;
    }

    /// <summary>A phone enters the code shown on a TV. If the phone is hosting, the TV shows that room straight away.</summary>
    public async Task<string?> PairScreen(string code, string ownerKey)
    {
        var fails = Context.Items[PairFailsKey] as int? ?? 0;
        if (fails >= MaxPairFails) return "Too many wrong codes. Reload the page to try again.";
        var hosted = TryGetPlayer(out var room, out var me) && room.IsHost(me) ? room.Code : null;
        var (error, moves) = screens.Pair(code ?? "", ownerKey, hosted);
        if (error is not null)
        {
            Context.Items[PairFailsKey] = fails + 1;
            return error;
        }
        await notifier.MoveScreensAsync(moves);
        return null;
    }

    /// <summary>The host's phone announces its room so paired TVs follow it.</summary>
    public async Task<string?> ShowOnScreens(string ownerKey)
    {
        if (!ScreenRegistry.ValidOwnerKey(ownerKey)) return "Invalid key.";
        if (!TryGetPlayer(out var room, out var me) || !room.IsHost(me)) return "Only the host's room is shown on TVs.";
        await notifier.MoveScreensAsync(screens.Show(ownerKey, room.Code));
        return null;
    }

    public async Task<string?> UnpairScreens(string ownerKey)
    {
        if (!ScreenRegistry.ValidOwnerKey(ownerKey)) return "Invalid key.";
        await notifier.MoveScreensAsync(screens.Unpair(ownerKey));
        return null;
    }

    public async Task<string?> Leave()
    {
        if (!TryGetPlayer(out var room, out var me)) return null;
        var error = room.Leave(me);
        if (error is not null) return error;
        Context.Items.Remove(PlayerKey);
        Context.Items.Remove(RoomKey);
        if (room.IsEmpty)
            await notifier.CloseAsync(room, room.Shutdown(), "Everyone has left the room.");
        else
            await notifier.PushAsync(room);
        return null;
    }

    /// <summary>The host ends the room for everyone: phones go home, TVs stop showing it, the code stops working.</summary>
    public async Task<string?> CloseRoom()
    {
        if (!TryGetPlayer(out var room, out var me)) return "Join a room first.";
        var (error, closure) = room.Close(me);
        if (error is not null) return error;
        Context.Items.Remove(PlayerKey);
        Context.Items.Remove(RoomKey);
        await notifier.CloseAsync(room, closure!, "The host closed the room.");
        return null;
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (rooms.Get(screens.Disconnect(Context.ConnectionId)) is { } watched)
            watched.Disconnect(Context.ConnectionId);
        if (Context.Items[RoomKey] is Room room)
        {
            room.Disconnect(Context.ConnectionId);
            await notifier.PushAsync(room);
        }
        await base.OnDisconnectedAsync(exception);
    }

    // ── Night ────────────────────────────────────────────────────────────

    public Task<string?> ChoosePlayers(int[] targets) => Act(seat => new ChoosePlayers(seat, targets));
    public Task<string?> ChooseCenter(int[] indices) => Act(seat => new ChooseCenter(seat, indices));
    public Task<string?> PickpocketDecide(bool swap) => Act(seat => new PickpocketDecide(seat, swap));
    /// <summary>Classic games: answer the night question "Who do you suspect?".</summary>
    public Task<string?> Suspect(int target) => Act(seat => new NameSuspect(seat, target));
    public Task<string?> Acknowledge() => Act(seat => new Acknowledge(seat));
    public Task<string?> TurnWind(bool clockwise) => Act(seat => new TurnWind(seat, clockwise));
    public Task<string?> Pass() => Act(seat => new Pass(seat));

    // ── Vote ─────────────────────────────────────────────────────────────

    public Task<string?> SelectVote(VoteChoice choice) => Act(seat => new SelectVote(seat, choice));
    public Task<string?> LockVote() => Act(seat => new LockVote(seat));

    // ── Host ─────────────────────────────────────────────────────────────

    public Task<string?> SetRoster(RoleId[]? roster) => Host((room, me) => room.SetRoster(me, roster));
    public Task<string?> SetPreset(string presetId) => Host((room, me) => room.SetPreset(me, presetId));
    public Task<string?> SetMode(GameMode mode) => Host((room, me) => room.SetMode(me, mode));
    public Task<string?> SetDaySeconds(int? seconds) => Host((room, me) => room.SetDaySeconds(me, seconds));
    public Task<string?> MoveSeat(string playerId, int index) => Host((room, me) => room.MoveSeat(me, playerId, index));
    public Task<string?> AddBots(int count) => Host((room, me) => room.AddBots(me, Math.Clamp(count, 1, 12)));
    public Task<string?> TransferHost(string playerId) => Host((room, me) => room.TransferHost(me, playerId));
    public Task<string?> HandSeat(int seat, string playerId) => Host((room, me) => room.HandSeat(me, seat, playerId));
    public Task<string?> StartGame() => Host((room, me) => room.StartGame(me));
    public Task<string?> ReturnToLobby() => Host((room, me) => room.ReturnToLobby(me));
    public Task<string?> Pause() => Host((room, me) => room.Pause(me));
    public Task<string?> Unpause() => Host((room, me) => room.Resume(me));
    public Task<string?> ForceStep() => Host((room, me) => room.ForceStep(me));
    public Task<string?> Ready() => Host((room, me) => room.Ready(me));
    public Task<string?> StartVotingNow() => Host((room, me) => room.StartVotingNow(me));

    public async Task<string?> Kick(string playerId)
    {
        if (!TryGetPlayer(out var room, out var me)) return "Join a room first.";
        var (error, connections) = room.Kick(me, playerId);
        if (error is not null) return error;
        await notifier.KickAsync(connections, "The host removed you from the room.");
        await notifier.PushAsync(room);
        return null;
    }

    // ── Plumbing ─────────────────────────────────────────────────────────

    private async Task<JoinResult> Bind(Room room, JoinResult result)
    {
        if (!result.Ok) return result;
        Context.Items[RoomKey] = room;
        Context.Items[PlayerKey] = result.PlayerId;
        await notifier.PushAsync(room);
        return result;
    }

    private bool TryGetPlayer(out Room room, out string playerId)
    {
        room = (Context.Items[RoomKey] as Room)!;
        playerId = (Context.Items[PlayerKey] as string)!;
        return room is not null && playerId is not null && room.HasMember(playerId);
    }

    private Task<string?> Act(Func<int, PlayerCommand> make) => Host((room, me) => room.Act(me, make));

    /// <summary>Run an operation as the bound player (the room checks host rights), then push on success.</summary>
    private async Task<string?> Host(Func<Room, string, string?> op)
    {
        if (!TryGetPlayer(out var room, out var me)) return "Join a room first.";
        var error = op(room, me);
        if (error is null) await notifier.PushAsync(room);
        return error;
    }
}
