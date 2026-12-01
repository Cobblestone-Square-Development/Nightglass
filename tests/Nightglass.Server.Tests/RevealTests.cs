using Microsoft.Extensions.Time.Testing;
using Nightglass.Contracts;
using Nightglass.Engine;
using Nightglass.Server.Rooms;

namespace Nightglass.Server.Tests;

/// <summary>A dealt game starts on the card screen and waits until every player has seen their card.</summary>
public class RevealTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 20, 0, 0, TimeSpan.Zero));
    private readonly Room _room;
    private readonly string[] _ids;

    public RevealTests()
    {
        _room = new Room("TEST", _time, new RoomOptions { AllowBots = true });
        _ids = new[] { "Ana", "Ben", "Cy" }.Select(n => _room.Join(n, $"conn-{n}").PlayerId!).ToArray();
        Assert.Null(_room.SetRoster(_ids[0], [RoleId.Werewolf, RoleId.Seer, RoleId.Villager, RoleId.Werewolf, RoleId.Villager, RoleId.Pickpocket]));
        Assert.Null(_room.StartGame(_ids[0]));
    }

    private void Advance(double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.25)
        {
            _time.Advance(TimeSpan.FromMilliseconds(250));
            _room.Tick();
        }
    }

    [Fact]
    public void Everyone_sees_only_their_card_until_all_are_ready()
    {
        var view = _room.ViewFor(_ids[1]);
        Assert.Equal(RoomPhase.Reveal, view.Phase);
        Assert.NotNull(view.StartingRole);
        Assert.Null(view.Prompt);
        Assert.Null(view.Step);
        Assert.Equal(RoomPhase.Reveal, _room.TableViewNow().Phase);

        Advance(60);                                    // nothing moves on its own
        Assert.Equal(RoomPhase.Reveal, _room.ViewFor(_ids[0]).Phase);
        Assert.NotNull(_room.Act(_ids[0], s => new ChooseCenter(s, [0])));

        Assert.Null(_room.Ready(_ids[0]));
        Assert.Null(_room.Ready(_ids[1]));
        Assert.Equal(2, _room.ViewFor(_ids[2]).ReadyCount);
        Assert.True(_room.ViewFor(_ids[1]).YouAreReady);
        Assert.False(_room.ViewFor(_ids[2]).YouAreReady);
        Assert.Equal(RoomPhase.Reveal, _room.ViewFor(_ids[2]).Phase);

        Assert.Null(_room.Ready(_ids[2]));
        Assert.Equal(RoomPhase.Night, _room.ViewFor(_ids[0]).Phase);
        Assert.NotNull(_room.ViewFor(_ids[0]).Step);
    }

    [Fact]
    public void Bots_are_ready_on_their_own()
    {
        Assert.Null(_room.ReturnToLobby(_ids[0]));
        Assert.Null(_room.AddBots(_ids[0], 1));
        Assert.Null(_room.SetRoster(_ids[0], [RoleId.Werewolf, RoleId.Seer, RoleId.Villager, RoleId.Villager, RoleId.Werewolf, RoleId.Villager, RoleId.Pickpocket]));
        Assert.Null(_room.StartGame(_ids[0]));
        foreach (var id in _ids) Assert.Null(_room.Ready(id));
        Assert.Equal(RoomPhase.Reveal, _room.ViewFor(_ids[0]).Phase);   // the bot hasn't looked yet
        Advance(3);
        Assert.Equal(RoomPhase.Night, _room.ViewFor(_ids[0]).Phase);
    }

    [Fact]
    public void The_host_can_start_without_the_stragglers()
    {
        Assert.Null(_room.Ready(_ids[0]));
        Assert.Equal("Only the host can do that.", _room.ForceStep(_ids[1]));
        Assert.Null(_room.ForceStep(_ids[0]));
        Assert.Equal(RoomPhase.Night, _room.ViewFor(_ids[2]).Phase);
    }

    private void ToDay()
    {
        foreach (var id in _ids) _room.Ready(id);
        for (var i = 0; i < 40 && _room.ViewFor(_ids[0]).Phase == RoomPhase.Night; i++)
        {
            Advance(9);
            if (_room.ViewFor(_ids[0]).Phase == RoomPhase.Night) _room.ForceStep(_ids[0]);
        }
        Assert.Equal(RoomPhase.Day, _room.ViewFor(_ids[0]).Phase);
    }

    [Fact]
    public void Anyone_can_press_vote_now_and_the_vote_starts_when_everyone_has()
    {
        ToDay();
        Assert.Null(_room.Ready(_ids[1]));
        Assert.Null(_room.Ready(_ids[2]));
        Assert.Equal(2, _room.ViewFor(_ids[0]).ReadyCount);
        Assert.True(_room.ViewFor(_ids[1]).YouAreReady);
        Assert.False(_room.ViewFor(_ids[0]).YouAreReady);
        Assert.Equal(RoomPhase.Day, _room.ViewFor(_ids[0]).Phase);

        Assert.Null(_room.Ready(_ids[0]));
        Assert.Equal(RoomPhase.Voting, _room.ViewFor(_ids[0]).Phase);
        Assert.Equal(0, _room.ViewFor(_ids[0]).ReadyCount);
    }

    [Fact]
    public void The_host_can_still_start_the_vote_straight_away()
    {
        ToDay();
        Assert.Null(_room.Ready(_ids[1]));
        Assert.Equal("Only the host can do that.", _room.StartVotingNow(_ids[1]));
        Assert.Null(_room.StartVotingNow(_ids[0]));
        Assert.Equal(RoomPhase.Voting, _room.ViewFor(_ids[2]).Phase);
    }
}
