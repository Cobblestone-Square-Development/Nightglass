using Microsoft.Extensions.Time.Testing;
using Nightglass.Server.Rooms;

namespace Nightglass.Server.Tests;

/// <summary>Pairing TVs at /tv to a host's phone.</summary>
public class ScreenTests
{
    private const string Key = "phone-secret-key-0123456789";
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-11-29T20:00:00Z"));
    private ScreenRegistry NewRegistry() => new(_time);

    [Fact]
    public void Unpaired_tv_shows_a_four_digit_code()
    {
        var view = NewRegistry().Watch("tv1", null);
        Assert.Matches("^[0-9]{4}$", view.PairCode!);
        Assert.Null(view.OwnerId);
        Assert.Null(view.RoomCode);
    }

    [Fact]
    public void Pairing_while_hosting_shows_that_room()
    {
        var screens = NewRegistry();
        var code = screens.Watch("tv1", null).PairCode!;

        Assert.NotNull(screens.Pair("0000" == code ? "1111" : "0000", Key, "ABCD").Error);
        var (error, moves) = screens.Pair(code, Key, "ABCD");

        Assert.Null(error);
        var move = Assert.Single(moves);
        Assert.Equal(("tv1", null, "ABCD"), (move.Connection, move.From, move.To));
        Assert.Equal(ScreenRegistry.OwnerIdFor(Key), move.View.OwnerId);
        Assert.Null(move.View.PairCode);
        Assert.NotNull(screens.Pair(code, Key, "ABCD").Error); // codes are single-use
    }

    [Fact]
    public void Codes_expire()
    {
        var screens = NewRegistry();
        var code = screens.Watch("tv1", null).PairCode!;
        _time.Advance(ScreenRegistry.CodeLifetime + TimeSpan.FromSeconds(1));
        Assert.NotNull(screens.Pair(code, Key, null).Error);
    }

    [Fact]
    public void Paired_tvs_follow_the_hosts_next_room_and_remember_after_reconnect()
    {
        var screens = NewRegistry();
        screens.Pair(screens.Watch("tv1", null).PairCode!, Key, "ABCD");
        screens.Pair(screens.Watch("tv2", null).PairCode!, Key, null);

        var moves = screens.Show(Key, "EFGH");
        Assert.Equal(["tv1", "tv2"], moves.Select(m => m.Connection).Order());
        Assert.All(moves, m => Assert.Equal("EFGH", m.To));
        Assert.Equal("ABCD", moves.Single(m => m.Connection == "tv1").From);
        Assert.Empty(screens.Show(Key, "EFGH")); // already there

        // TV reloads: it presents the owner id it saved and lands in the current room.
        Assert.Equal("EFGH", screens.Disconnect("tv1"));
        var back = screens.Watch("tv1-again", ScreenRegistry.OwnerIdFor(Key));
        Assert.Equal("EFGH", back.RoomCode);
        Assert.Null(back.PairCode);
    }

    [Fact]
    public void Another_hosts_rooms_never_reach_my_tv()
    {
        var screens = NewRegistry();
        screens.Pair(screens.Watch("tv1", null).PairCode!, Key, "ABCD");
        Assert.Empty(screens.Show("someone-elses-key-0123456789", "ZZZZ"));
    }

    [Fact]
    public void Unpairing_puts_tvs_back_to_a_code()
    {
        var screens = NewRegistry();
        screens.Pair(screens.Watch("tv1", null).PairCode!, Key, "ABCD");
        var move = Assert.Single(screens.Unpair(Key));
        Assert.Equal(("ABCD", (string?)null), (move.From, move.To));
        Assert.Null(move.View.OwnerId);
        Assert.Matches("^[0-9]{4}$", move.View.PairCode!);
    }
}
