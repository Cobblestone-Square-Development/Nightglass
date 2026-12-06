using Bunit;
using Nightglass.Engine;
using Nightglass.Web.Components;
using Nightglass.Web.Services;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>The Weathervane on the phone, and in the review.</summary>
public class Wave3UiTests
{
    /// <summary>P0 Werewolf, P1 Weathervane, P2 Seer, P3 Villager, P4 Hunter; the wind turns clockwise.</summary>
    private static Table WindGame(int me)
    {
        var t = new Table(me, Werewolf, Weathervane, Seer, Villager, Hunter, Villager, Villager, Gravedigger);
        t.Start();
        t.SkipTo(Weathervane);
        return t;
    }

    [Fact]
    public void Weathervane_turns_the_wind_clockwise()
    {
        using var t = WindGame(1);
        var cut = t.Render();
        Assert.Equal("The Weathervane wakes", cut.HudTitle());
        Assert.Contains("Turn the wind", cut.Instruction());
        Assert.Equal(["↻ Clockwise", "↺ Counter-clockwise"], cut.Choices());
        Assert.True(cut.HasButton("Skip my action"));

        cut.Choose("↻ Clockwise");
        Assert.Equal(["TurnWind"], t.Client.Calls);
        Assert.Equal(["You turned the wind clockwise. Every other player's card moved one seat."], cut.RevealLines());
    }

    [Fact]
    public void Weathervane_may_skip()
    {
        using var t = WindGame(1);
        var cut = t.Render();
        cut.Press("Skip my action");
        Assert.Equal(["You chose not to act."], cut.RevealLines());
    }

    [Fact]
    public void Weathervanes_step_is_not_your_turn()
    {
        using var t = WindGame(0);
        var cut = t.Render();
        Assert.Contains("Not your turn", cut.Eyebrow());
        Assert.Empty(cut.Choices());
    }

    [Fact]
    public void Replay_and_story_follow_the_wind()
    {
        using var t = WindGame(0);
        t.Act(1, s => new TurnWind(s, false));
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        t.Advance(20);
        var result = t.View.Result!;

        var step = Replay.Build(result, t.Names).Single(s => s.Line.Contains("wind"));
        Assert.Equal("P1 (Weathervane) turned the wind counter-clockwise: every other player's card moved one seat.", step.Line);
        Assert.Equal(4, step.Moved.Count);
        Assert.DoesNotContain(SlotRef.Player(1), step.Moved);

        var turn = result.Story!.Single(sec => sec.Heading.EndsWith("· Weathervane"));
        Assert.Contains("→ P4 now has the Werewolf card.", turn.Lines);
        Assert.Equal(4, turn.Lines.Count(l => l.StartsWith("→ ")));

        // The sliding-card replay marks all four moved cards.
        var cut = t.Render<NightReplay>(ps => ps.Add(p => p.Result, result).Add(p => p.Names, t.View.SeatNames));
        for (var i = 0; i < 20 && !cut.Find(".replay-line").TextContent.Contains("wind"); i++) cut.Find(".replay-board").Click();
        Assert.Equal(4, cut.FindAll(".replay-card.moved").Count);
    }

    [Fact]
    public void Every_weathervane_event_has_wording()
    {
        RoleId[] roster = [Mimic, Werewolf, Werewolf, Weathervane, Meddler, Seer, Villager, Villager, Hunter];
        for (ulong seed = 0; seed < 200; seed++)
        {
            var setup = new GameSetup(["A", "B", "C", "D", "E", "F"], roster);
            var game = RandomBot.PlayRandomGame(setup, seed, seed + 1);
            for (var seat = 0; seat < game.PlayerCount; seat++)
                foreach (var e in Review.WhatTheyKnew(game, seat))
                    Assert.False(string.IsNullOrWhiteSpace(Text.Describe(e, setup.Players, seat)), $"No wording for {e}");
        }
    }
}
