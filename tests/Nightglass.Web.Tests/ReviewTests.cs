using Bunit;
using Nightglass.Contracts;
using Nightglass.Engine;
using Nightglass.Web.Components;
using Nightglass.Web.Services;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>Milestone 5: the night replay, "who knew what", the share image and the TV replay.</summary>
public class ReviewTests
{
    private static ResultInfo ResultOf(Game game) => new(
        game.Outcome!, Review.Table(game), Review.NightFrames(game),
        Enumerable.Range(0, game.PlayerCount).Select(s => Review.WhatTheyKnew(game, s)).ToList(),
        game.Events.OfType<PlayerDied>().ToList(), game.Events.OfType<PlayerSaved>().ToList());

    /// <summary>P0 Seer, P1 Werewolf, P2 Meddler, P3 Villager. Seer looks at P1; Meddler swaps P1 and P3.</summary>
    private static (Table T, ResultInfo Result) SeerAndMeddlerGame()
    {
        var t = new Table(0, Seer, Werewolf, Meddler, Villager, Villager, Villager, Hunter);
        t.Start();
        t.SkipTo(Seer);
        t.Act(0, s => new ChoosePlayers(s, [1]));
        t.SkipTo(Meddler);
        t.Act(2, s => new ChoosePlayers(s, [1, 3]));
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        for (var seat = 0; seat < 4; seat++) t.Act(seat, s => new SelectVote(s, VoteChoice.For(seat == 3 ? 0 : 3)));
        for (var seat = 0; seat < 4; seat++) t.Act(seat, s => new LockVote(s));
        return (t, t.View.Result!);
    }

    [Fact]
    public void Replay_captions_each_action_and_moves_the_cards()
    {
        var (t, result) = SeerAndMeddlerGame();
        using var _ = t;
        var steps = Replay.Build(result, t.Names);

        Assert.Equal(
        [
            "Everyone gets a card. Three go to the center.",
            "P1 (Werewolf) woke as the only Werewolf.",
            "P1 (Werewolf) ran out of time.",
            "P0 (Seer) looked at P1's card: Werewolf.",
            "P2 (Meddler) swapped P1's card and P3's card.",
            "These are the final cards. P3 died. The village wins.",
        ], steps.Select(s => s.Line));
        Assert.Equal(["The deal", "The Werewolves wake", "The Werewolves wake", "The Seer wakes", "The Meddler wakes", "Dawn"],
            steps.Select(s => s.Heading));

        var seer = steps[3];
        Assert.Equal([SlotRef.Player(1)], seer.Looked);
        Assert.Equal(0, seer.Actor);

        var swap = steps[4];
        Assert.Equal([SlotRef.Player(1), SlotRef.Player(3)], swap.Moved.OrderBy(s => s.Index));
        // The wolf card itself travelled from seat 1 to seat 3, keeping its identity (that's what animates).
        Assert.Equal(steps[3].Players[1].Id, swap.Players[3].Id);
        Assert.Equal(Werewolf, swap.Players[3].Role);
        Assert.Equal(Villager, swap.Players[1].Role);
    }

    [Fact]
    public void Replay_names_the_mimic_and_merges_wolves_who_saw_each_other()
    {
        using var t = new Table(0, Mimic, Seer, Werewolf, Werewolf, Villager, Villager, Villager);
        t.Start();
        t.Act(0, s => new ChoosePlayers(s, [1]));
        t.SkipTo(Seer);
        t.Act(1, s => new ChoosePlayers(s, [2]));
        t.Act(0, s => new ChoosePlayers(s, [3]));
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        t.Advance(20);
        var lines = Replay.Build(t.View.Result!, t.Names).Select(s => s.Line).ToList();

        Assert.Contains("P0 (Mimic) looked at P1's card and became the Seer.", lines);
        Assert.Contains("P2 and P3 woke as Werewolves and saw each other.", lines);
        Assert.Contains("P1 (Seer) looked at P2's card: Werewolf.", lines);
        Assert.Contains("P0 (Mimic, as Seer) looked at P3's card: Werewolf.", lines);
        Assert.Single(lines, l => l.Contains("woke as Werewolves"));
    }

    [Fact]
    public void Replay_of_random_games_ends_on_the_real_final_cards_and_captions_every_action()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            var n = 3 + (int)(seed % 8);
            var setup = new GameSetup(Enumerable.Range(0, n).Select(i => $"P{i}").ToList(), Presets.ForPlayers(n)!.Roster);
            var game = RandomBot.PlayRandomGame(setup, seed, seed + 7);
            var result = ResultOf(game);
            var steps = Replay.Build(result, setup.Players);

            var last = steps[^1];
            Assert.Equal(result.Outcome.FinalCenterRoles, last.Center.Select(c => c.Effective));
            // Final roles count a Mimic card as the role it copied.
            Assert.Equal(result.Table.Select(r => r.Final), last.Players.Select(c => c.Effective));

            var actions = game.Events.Count(e => e is CardViewed or CardsSwapped or MimicCopied or PickpocketKept or ActionSkipped);
            Assert.True(steps.Count >= actions + 2, $"seed {seed}: {steps.Count} steps for {actions} actions");
            Assert.All(steps, s => Assert.False(string.IsNullOrWhiteSpace(s.Line)));
        }
    }

    [Fact]
    public void What_happened_lists_the_deal_each_turn_where_cards_went_and_the_vote()
    {
        var (t, _) = SeerAndMeddlerGame();
        using var __ = t;
        var story = t.View.Result!.Story!;
        Assert.Equal("The deal", story[0].Heading);
        Assert.Equal(t.View.SeatNames.Count + 1, story[0].Lines.Count);      // everyone, then the center
        Assert.StartsWith("In the center: ", story[0].Lines[^1]);
        var meddler = story.Single(sec => sec.Heading.EndsWith("· Meddler"));
        Assert.StartsWith("Turn ", meddler.Heading);
        Assert.Equal("P2 (Meddler) swapped P1's card and P3's card.", meddler.Lines[0]);
        Assert.Equal(2, meddler.Lines.Count(l => l.StartsWith("→ ") && l.Contains(" now has the ")));
        Assert.Equal(["The vote", "The end"], story.TakeLast(2).Select(sec => sec.Heading));
        Assert.Equal("The village wins.", story[^1].Lines.Single());
    }

    [Fact]
    public void Replay_steps_through_the_night_and_cards_slide()
    {
        var (t, _) = SeerAndMeddlerGame();
        using var __ = t;
        // The sliding-card replay (on the TV's table screen).
        var cut = t.Render<NightReplay>(ps => ps.Add(p => p.Result, t.View.Result!).Add(p => p.Names, t.View.SeatNames));

        Assert.Equal("Everyone gets a card. Three go to the center.", cut.Find(".replay-line").TextContent.Trim());
        string WolfLeft() => cut.FindAll(".replay-card").Single(c => c.TextContent.Contains("Werewolf")).GetAttribute("style")!;
        var before = WolfLeft();
        for (var i = 0; i < 4; i++) cut.Find(".replay-board").Click();
        Assert.Equal("P2 (Meddler) swapped P1's card and P3's card.", cut.Find(".replay-line").TextContent.Trim());
        Assert.NotEqual(before, WolfLeft());
        Assert.Equal(2, cut.FindAll(".replay-card.moved").Count);
        Assert.Contains("5 of 6", cut.Find(".replay-head .eyebrow").TextContent);
    }

    [Fact]
    public void Who_knew_what_shows_any_players_phone()
    {
        var (t, _) = SeerAndMeddlerGame();
        using var __ = t;
        var cut = t.Render();
        cut.OpenTray();
        cut.FindAll(".tabs button").Single(b => b.TextContent == "Who knew what").Click();

        Assert.Equal(["You were dealt the Seer.", "P1's card: Werewolf."], Lines());
        cut.FindAll(".who-picker button").Single(b => b.TextContent == "P2").Click();
        Assert.Equal(["You were dealt the Meddler.", "You swapped P1's and P3's cards."], Lines());
        cut.FindAll(".who-picker button").Single(b => b.TextContent == "P3").Click();
        Assert.Equal(["You were dealt a Villager."], Lines());

        string[] Lines() => cut.FindAll(".knew-list li").Select(l => l.TextContent.Trim()).ToArray();
    }

    [Fact]
    public void Share_draws_the_results_card()
    {
        var (t, _) = SeerAndMeddlerGame();
        using var __ = t;
        var share = t.JSInterop.Setup<string>("nightglass.shareResults", _ => true).SetResult("shared");
        var cut = t.Render();
        cut.Find(".share-results").Click();

        var card = Assert.IsType<ShareCard>(Assert.Single(share.Invocations).Arguments[0]);
        Assert.Equal("The village wins.", card.Verdict); // P3 ended up holding the Werewolf
        Assert.Equal("P3 died.", card.Deaths);
        Assert.Equal(["P0", "P1", "P2", "P3"], card.Rows.Select(r => r.Name));
        Assert.Equal(("Werewolf", "Villager"), (card.Rows[1].Starting.Name, card.Rows[1].Final.Name));
        Assert.Equal("wolves", card.Rows[3].Final.Team);
        Assert.True(card.Rows[3].Died);
        Assert.Equal(3, card.Center.Count);
        cut.WaitForAssertion(() => Assert.Equal("Shared", cut.Find(".share-results").TextContent.Trim()));
    }

    [Fact]
    public void Tv_offers_the_replay_after_the_reveal()
    {
        var (t, _) = SeerAndMeddlerGame();
        using var __ = t;
        var cut = t.RenderTable();
        Assert.Empty(cut.FindAll(".table-replay-actions"));
        cut.Find(".skip").Click();
        cut.FindAll(".table-replay-actions button").Single(b => b.TextContent == "Replay the night").Click();

        Assert.NotNull(cut.Find(".replay.large"));
        cut.FindAll(".table-replay-actions button").Single(b => b.TextContent == "Back to the results").Click();
        Assert.NotEmpty(cut.FindAll(".final-cards"));
    }
}
