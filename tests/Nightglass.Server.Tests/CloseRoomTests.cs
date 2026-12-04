using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Nightglass.Contracts;
using Nightglass.Server.Rooms;

namespace Nightglass.Server.Tests;

/// <summary>Closing rooms: by the host, when the last player leaves, and when nobody has been around for a while.</summary>
public class CloseRoomTests
{
    private static readonly TimeSpan Idle = TimeSpan.FromHours(2);
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 20, 0, 0, TimeSpan.Zero));
    private readonly RoomOptions _options = new() { AllowBots = true, IdleExpiry = Idle, WaitForReady = false };
    private readonly Room _room;

    public CloseRoomTests() => _room = new Room("TEST", _time, _options);

    private string Join(string name)
    {
        var result = _room.Join(name, $"conn-{name}");
        Assert.True(result.Ok, result.Error);
        return result.PlayerId!;
    }

    [Fact]
    public void Only_the_host_can_close_and_everyone_watching_is_reported()
    {
        var ana = Join("Ana");
        var ben = Join("Ben");
        _room.WatchTable("tv");

        Assert.NotNull(_room.Close(ben).Error);
        Assert.False(_room.Closed);

        var (error, closure) = _room.Close(ana);
        Assert.Null(error);
        Assert.True(_room.Closed);
        Assert.Equal(["conn-Ana", "conn-Ben"], closure!.Phones.Order());
        Assert.Equal(["tv"], closure.Tables);
        Assert.False(_room.HasMember(ben));
    }

    [Fact]
    public void Host_can_close_in_the_middle_of_a_game()
    {
        var ana = Join("Ana");
        Join("Ben");
        Join("Cy");
        Assert.Null(_room.StartGame(ana));
        Assert.Equal(RoomPhase.Night, _room.ViewFor(ana)!.Phase);

        Assert.Null(_room.Close(ana).Error);
        Assert.True(_room.Closed);
    }

    [Fact]
    public void A_closed_room_cannot_be_joined_or_rejoined()
    {
        var ana = _room.Join("Ana", "c1");
        _room.Close(ana.PlayerId!);

        Assert.Contains("closed", _room.Join("Ben", "c2").Error);
        Assert.Contains("closed", _room.Resume(ana.Token!, "c3").Error);
    }

    [Fact]
    public void A_room_with_a_connected_phone_never_expires()
    {
        Join("Ana");
        _time.Advance(TimeSpan.FromHours(10));
        Assert.False(_room.IsAbandoned(Idle));
    }

    [Fact]
    public void Expires_two_hours_after_the_last_phone_disconnects()
    {
        Join("Ana");
        Join("Ben");
        _time.Advance(TimeSpan.FromHours(5)); // a long break with phones open
        _room.Disconnect("conn-Ana");
        _time.Advance(TimeSpan.FromMinutes(30));
        _room.Disconnect("conn-Ben");

        _time.Advance(Idle - TimeSpan.FromMinutes(1));
        Assert.False(_room.IsAbandoned(Idle));
        _time.Advance(TimeSpan.FromMinutes(2));
        Assert.True(_room.IsAbandoned(Idle));
    }

    [Fact]
    public void A_tv_left_on_does_not_keep_a_room_alive()
    {
        Join("Ana");
        _room.WatchTable("tv");
        _room.Disconnect("conn-Ana");
        _time.Advance(Idle + TimeSpan.FromMinutes(1));
        Assert.True(_room.IsAbandoned(Idle));
    }

    [Fact]
    public void A_room_with_only_bots_is_abandoned()
    {
        var ana = Join("Ana");
        Assert.Null(_room.AddBots(ana, 2));
        Assert.Null(_room.Leave(ana));
        Assert.True(_room.IsEmpty);
        Assert.True(_room.IsAbandoned(Idle));
    }

    [Fact]
    public void Sweep_removes_expired_rooms_and_frees_the_code()
    {
        var rooms = new RoomManager(_time, Options.Create(_options));
        var room = rooms.Create("me")!;
        room.Join("Ana", "c1");
        room.Disconnect("c1");

        Assert.Empty(rooms.Sweep());
        _time.Advance(Idle + TimeSpan.FromMinutes(1));
        Assert.Same(room, Assert.Single(rooms.Sweep()));
        Assert.Null(rooms.Get(room.Code));
    }

    [Fact]
    public void Paired_tvs_on_a_closed_room_go_back_to_waiting()
    {
        const string key = "phone-secret-key-0123456789";
        var screens = new ScreenRegistry(_time);
        var code = screens.Watch("tv1", null).PairCode!;
        screens.Pair(code, key, "ABCD");
        screens.Watch("tv2", ScreenRegistry.OwnerIdFor(key));

        var moves = screens.RoomClosed("ABCD");

        Assert.Equal(["tv1", "tv2"], moves.Select(m => m.Connection).Order());
        Assert.All(moves, m => Assert.Null(m.View.RoomCode));
        Assert.All(moves, m => Assert.Equal(ScreenRegistry.OwnerIdFor(key), m.View.OwnerId)); // still paired
        // A TV reloading afterwards doesn't land back in the closed room.
        Assert.Null(screens.Watch("tv3", ScreenRegistry.OwnerIdFor(key)).RoomCode);
    }
}
