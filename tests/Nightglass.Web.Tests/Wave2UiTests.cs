using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Nightglass.Contracts;
using Nightglass.Engine;
using Nightglass.Web.Components;
using Nightglass.Web.Services;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>Wave 2 roles on the phone and the TV: their night screens, the dawn reveal and the review.</summary>
public class Wave2UiTests
{
    [Fact]
    public void Spy_wakes_with_the_wolf_and_taps_blind()
    {
        using var t = new Table(1, Werewolf, Spy, Villager, Seer, Villager, Werewolf);
        t.Start();
        var cut = t.Render();

        Assert.Contains("they think you're one of them", cut.Instruction());
        Assert.Equal(["The Werewolves: P0. They think you're one of them."], cut.RevealLines());
        Assert.Equal(["1", "2", "3"], cut.Choices());
        Assert.False(cut.HasButton("Skip my action"));
        cut.Choose("1");
        cut.Press("Confirm");
        Assert.Equal(["ChooseCenter"], t.Client.Calls);
        Assert.Equal(["The Werewolves: P0. They think you're one of them."], cut.RevealLines());
    }

    [Fact]
    public void A_wolf_with_only_the_spy_beside_it_sees_a_fellow_wolf()
    {
        using var t = new Table(0, Werewolf, Spy, Villager, Seer, Villager, Werewolf);
        t.Start();
        var cut = t.Render();
        Assert.Contains("fellow wolves", cut.Instruction());
        Assert.Equal(["Your fellow wolf: P1."], cut.RevealLines());
    }

    [Fact]
    public void Wolf_shaman_sees_the_wolves_and_the_spy()
    {
        using var t = new Table(2, Werewolf, Spy, WolfShaman, Villager, Seer, Villager, Werewolf);
        t.Start();
        t.SkipTo(WolfShaman);
        var cut = t.Render();
        Assert.Equal("The Wolf Shaman wakes", cut.HudTitle());
        Assert.Equal(["The Werewolves: P0. The Spy: P1."], cut.RevealLines());
        cut.Press("Got it");
        Assert.Equal(["Acknowledge"], t.Client.Calls);
        Assert.Contains("Done", cut.Eyebrow());
    }

    [Fact]
    public void Apprentice_jester_sees_the_jester()
    {
        using var t = new Table(0, ApprenticeJester, Jester, Werewolf, Villager, Seer, Villager, Werewolf);
        t.Start();
        t.SkipTo(ApprenticeJester);
        var cut = t.Render();
        Assert.Equal(["The Jester: P1."], cut.RevealLines());
        cut.Press("Got it");
        Assert.Contains("Done", cut.Eyebrow());
    }

    [Fact]
    public void Matchmaker_binds_two_players()
    {
        using var t = new Table(0, Matchmaker, Werewolf, Villager, Seer, Villager, Hunter);
        t.Start();
        t.SkipTo(Matchmaker);
        var cut = t.Render();
        Assert.Equal(["You", "P1", "P2"], cut.Choices());
        cut.Choose("P1", "P2");
        cut.Press("Confirm");
        Assert.Equal(["You bound P1's and P2's cards. If one card's holder dies, so does the other's."], cut.RevealLines());
    }

    [Fact]
    public void Matchmaker_may_bind_themselves()
    {
        using var t = new Table(0, Matchmaker, Werewolf, Villager, Seer, Villager, Hunter);
        t.Start();
        t.SkipTo(Matchmaker);
        var cut = t.Render();
        cut.Choose("You", "P2");
        cut.Press("Confirm");
        Assert.Equal(["You bound your card to P2's. If one card's holder dies, so does the other's."], cut.RevealLines());
    }

    [Fact]
    public void Matchmakers_step_is_not_your_turn()
    {
        using var t = new Table(2, Matchmaker, Werewolf, Villager, Seer, Villager, Hunter);
        t.Start();
        t.SkipTo(Matchmaker);
        var cut = t.Render();
        Assert.Equal("Stare at your phone it's night time", cut.HudTitle());
        Assert.Empty(cut.Choices());
    }

    /// <summary>P0 Protector, P1 Matchmaker, P2 Werewolf, P3 and P4 Villagers. P2 and P3 are bound.</summary>
    private static Table BoundGame(params int[] votes)
    {
        var t = new Table(0, Protector, Matchmaker, Werewolf, Villager, Villager, Seer, Hunter, Gravedigger);
        t.Start();
        t.SkipTo(Matchmaker);
        t.Act(1, s => new ChoosePlayers(s, [2, 3]));
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        for (var seat = 0; seat < votes.Length; seat++)
        {
            var target = votes[seat];
            t.Act(seat, s => new SelectVote(s, VoteChoice.For(target)));
            t.Act(seat, s => new LockVote(s));
        }
        return t;
    }

    [Fact]
    public void Dawn_reveal_shows_a_bond_taking_someone_down()
    {
        using var t = BoundGame(4, 3, 3, 4, 3);
        var cut = t.RenderTable();
        cut.Find(".skip").Click();

        var deaths = cut.FindAll(".death").Select(d => Normalize(d.TextContent)).ToList();
        Assert.Equal(2, deaths.Count);
        Assert.StartsWith("☠ P3 dies and was Villager", deaths[0]);
        Assert.StartsWith("☠ P2 is bound to P3 and dies with them and was Werewolf", deaths[1]);
        Assert.Equal("The village wins.", cut.Find(".table-verdict").TextContent.Trim());
    }

    [Fact]
    public void Dawn_reveal_shows_the_protector_saving_someone()
    {
        // The Protector votes P2, so the bond from P3's death can't take P2.
        using var t = BoundGame(2, 3, 3, 2, 3);
        var cut = t.RenderTable();
        cut.Find(".skip").Click();

        var lines = cut.FindAll(".death").Select(d => Normalize(d.TextContent)).ToList();
        Assert.Equal(2, lines.Count);
        Assert.StartsWith("☠ P3 dies", lines[0]);
        Assert.Equal("⛨ P2 is saved by the Protector, P0.", lines[1]);
        Assert.Single(cut.FindAll(".death.saved"));
        Assert.Equal("The werewolves win.", cut.Find(".table-verdict").TextContent.Trim());
    }

    [Fact]
    public void Results_explain_chain_deaths_and_saves()
    {
        using var t = BoundGame(4, 3, 3, 4, 3);
        var cut = t.Render();
        Assert.Equal("P3 is voted out. P2 is bound to P3 and dies with them.", cut.Find(".result-fates").TextContent.Trim());
        Assert.Equal("The vote is over", cut.Find(".reveal-show h2").TextContent.Trim());   // the build-up plays first
        var vote = t.View.Result!.Story!.Single(sec => sec.Heading == "The vote").Lines;
        Assert.Contains("P3 is voted out.", vote);
        Assert.Contains("P2 is bound to P3 and dies with them.", vote);

        using var saved = BoundGame(2, 3, 3, 2, 3);
        var cut2 = saved.Render();
        Assert.Equal("P3 is voted out. P2 is saved by the Protector, P0.", cut2.Find(".result-fates").TextContent.Trim());
    }

    [Fact]
    public void Verdict_names_the_jester_and_the_apprentice()
    {
        using var t = new Table(0, ApprenticeJester, Jester, Werewolf, Villager, Seer, Villager, Werewolf);
        t.Start();
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        int[] votes = [1, 0, 1, 1];
        for (var seat = 0; seat < votes.Length; seat++)
        {
            var target = votes[seat];
            t.Act(seat, s => new SelectVote(s, VoteChoice.For(target)));
            t.Act(seat, s => new LockVote(s));
        }
        var cut = t.Render();
        Assert.Equal("You won", cut.HudTitle());
        Assert.Equal("The werewolves, the Jester and the Apprentice Jester win.", cut.Instruction());
    }

    [Fact]
    public void Replay_captions_the_spy_the_shaman_and_the_bond()
    {
        using var t = new Table(0, Werewolf, Spy, WolfShaman, Matchmaker, Villager, Seer, Villager, Gravedigger);
        t.Start();
        t.Act(0, s => new ChooseCenter(s, [0]));
        t.Act(1, s => new ChooseCenter(s, [0]));
        t.SkipTo(WolfShaman);
        t.Act(2, s => new Acknowledge(s));
        t.SkipTo(Matchmaker);
        t.Act(3, s => new ChoosePlayers(s, [0, 4]));
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        t.Advance(20);
        var lines = Replay.Build(t.View.Result!, t.Names).Select(s => s.Line).ToList();

        Assert.Contains("P0 (Werewolf) woke as a Werewolf.", lines);
        Assert.Contains("P1 (Spy) woke with P0, who took them for a Werewolf.", lines);
        Assert.Contains("P2 (Wolf Shaman) saw the Werewolves: P0, and the Spy: P1.", lines);
        Assert.Contains("P3 (Matchmaker) bound P0's and P4's cards.", lines);
    }

    [Fact]
    public void Replay_draws_a_thread_between_bound_cards_that_follows_them()
    {
        // P0 Matchmaker binds P1 (Werewolf) and P2; the Meddler (P3) then moves P1's card to P4.
        using var t = new Table(0, Matchmaker, Werewolf, Villager, Meddler, Villager, Seer, Villager, Hunter);
        t.Start();
        t.SkipTo(Matchmaker);
        t.Act(0, s => new ChoosePlayers(s, [1, 2]));
        t.SkipTo(Meddler);
        t.Act(3, s => new ChoosePlayers(s, [1, 4]));
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        t.Advance(20);
        // The sliding-card replay (on the TV's table screen).
        var cut = t.Render<NightReplay>(ps => ps.Add(p => p.Result, t.View.Result!).Add(p => p.Names, t.View.SeatNames));

        string Line() => cut.Find(".replay-line").TextContent.Trim();
        for (var i = 0; i < 20 && !Line().Contains("bound"); i++)
        {
            Assert.Empty(cut.FindAll(".replay-thread")); // no thread before the bond
            cut.Find(".replay-board").Click();
        }
        var thread = cut.Find(".replay-thread");
        var before = (thread.GetAttribute("x1"), thread.GetAttribute("y1"), thread.GetAttribute("x2"), thread.GetAttribute("y2"));
        Assert.Equal(2, cut.FindAll(".replay-card.bound").Count);

        while (!Line().Contains("swapped")) cut.Find(".replay-board").Click();
        var moved = cut.Find(".replay-thread");
        Assert.Contains("late", moved.ClassList); // reappears once the cards have slid
        Assert.NotEqual(before, (moved.GetAttribute("x1"), moved.GetAttribute("y1"), moved.GetAttribute("x2"), moved.GetAttribute("y2")));
        // The bound Werewolf card now sits at P4, and still carries the bond.
        Assert.Contains(cut.FindAll(".replay-card.bound"), c => c.TextContent.Contains("Werewolf"));
    }

    [Fact]
    public void Replay_shows_the_wolves_waking_before_a_spy_in_a_lower_seat()
    {
        using var t = new Table(0, Spy, Werewolf, Werewolf, Villager, Seer, Villager);
        t.Start();
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        t.Advance(20);
        var lines = Replay.Build(t.View.Result!, t.Names).Select(s => s.Line).ToList();
        var wolves = lines.IndexOf("P1 and P2 woke as Werewolves and saw each other.");
        var spy = lines.IndexOf("P0 (Spy) woke with P1 and P2, who took them for a Werewolf.");
        Assert.True(wolves >= 0 && spy > wolves, string.Join(" / ", lines));
    }

    [Fact]
    public void Spy_rules_say_it_wakes_with_the_werewolves()
    {
        using var t = new Table(0, Werewolf, Spy, Villager, Seer, Villager, Werewolf);
        t.Start();
        var sheet = t.Render<RoleSheet>();
        t.Services.GetRequiredService<UiState>().Inspect(Spy);
        sheet.WaitForAssertion(() => Assert.Contains("Wakes with the Werewolves, 1st of 2 this game.", sheet.Markup));
    }

    [Fact]
    public void Every_wave_2_private_event_has_wording()
    {
        RoleId[] roster =
        [
            Mimic, Werewolf, Werewolf, Spy, WolfShaman, Henchman, ApprenticeJester, Jester, Matchmaker, Seer,
            Protector, Hunter, Villager,
        ];
        for (ulong seed = 0; seed < 300; seed++)
        {
            var setup = new GameSetup(["A", "B", "C", "D", "E", "F", "G", "H", "I", "J"], roster);
            var game = RandomBot.PlayRandomGame(setup, seed, seed + 1);
            for (var seat = 0; seat < game.PlayerCount; seat++)
                foreach (var e in Review.WhatTheyKnew(game, seat))
                    Assert.False(string.IsNullOrWhiteSpace(Text.Describe(e, setup.Players, seat)), $"No wording for {e}");

            var result = new ResultInfo(game.Outcome!, Review.Table(game), Review.NightFrames(game),
                Enumerable.Range(0, game.PlayerCount).Select(s => Review.WhatTheyKnew(game, s)).ToList(),
                game.Events.OfType<PlayerDied>().ToList(), game.Events.OfType<PlayerSaved>().ToList());
            Assert.All(Replay.Build(result, setup.Players), s => Assert.False(string.IsNullOrWhiteSpace(s.Line)));
            Assert.All(Text.Fates(result.Deaths, result.Saves), f => Assert.False(string.IsNullOrWhiteSpace(Text.Fate(f, setup.Players))));
        }
    }

    private static string Normalize(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
