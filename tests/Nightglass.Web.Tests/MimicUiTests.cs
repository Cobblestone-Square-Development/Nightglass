using Bunit;
using Nightglass.Contracts;
using Nightglass.Engine;
using Nightglass.Web.Pages;
using Nightglass.Web.Services;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>The Mimic phone, copying every possible role, from the copy through its borrowed night action.</summary>
public class MimicUiTests
{
    public static TheoryData<RoleId> CopyableRoles() => new(Enum.GetValues<RoleId>().Where(r => r != Mimic));

    /// <summary>Same table shape as the engine matrix: 0 = Mimic, 1 = copied role, 2 = Werewolf, rest quiet.</summary>
    private static RoleId[] DealFor(RoleId copied)
    {
        RoleId[] fillers = [Werewolf, Villager, Villager, Villager, Seer, Gravedigger, Hunter, Jester];
        var deal = new List<RoleId> { Mimic, copied };
        foreach (var f in fillers)
        {
            if (deal.Count == 8) break;
            if (deal.Count(r => r == f) >= Roles.Get(f).MaxCopies) continue;
            if (f == copied && copied is not (Werewolf or Villager)) continue;
            deal.Add(f);
        }
        return deal.ToArray();
    }

    /// <summary>Do whatever the real prompt asks, through the UI, taking the first options.</summary>
    private static void ActThroughUi(IRenderedComponent<RoomPage> cut)
    {
        if (cut.HasButton("Take it")) { cut.Press("Keep mine"); return; }
        foreach (var label in new[] { "Got it", "Sleepwalk" })
            if (cut.HasButton(label)) { cut.Press(label); return; }
        var confirm = cut.Button("Confirm");
        foreach (var choice in cut.FindAll(".panel .choice").Select(c => c.TextContent.Trim()).ToList())
        {
            if (!cut.Button("Confirm").HasAttribute("disabled")) break;
            cut.Choose(choice);
        }
        cut.Press("Confirm");
        if (cut.HasButton("Keep mine")) cut.Press("Keep mine");
    }

    [Theory]
    [MemberData(nameof(CopyableRoles))]
    public void Mimic_phone_copies_then_acts_as_the_copied_role(RoleId copied)
    {
        using var t = new Table(0, DealFor(copied));
        t.Start();
        var cut = t.Render();

        // The copy.
        Assert.Contains("become their role", cut.Instruction());
        Assert.Equal(["P1", "P2", "P3", "P4"], cut.Choices());
        cut.Choose("P1");
        cut.Press("Confirm");
        Assert.Equal([$"You copied P1. You are now {Text.WithArticle(copied)}."], cut.RevealLines());

        var def = Roles.Get(copied);
        if (Roles.StepOf(copied) is not { } stepRole)
        {
            // No night action: every later step is a decoy.
            while (t.View.Phase == RoomPhase.Night)
            {
                t.Advance(9);
                if (t.View.Phase != RoomPhase.Night) break;
                Assert.True(t.View.Prompt!.IsDecoy);
                t.Room.ForceStep(t.Host);
                t.Client.Sync();
            }
            return;
        }

        t.SkipTo(stepRole);
        // The night moved on before the Mimic tapped anything: what they copied is still up until they've read it.
        Assert.Contains("What you saw", cut.Eyebrow());
        Assert.Equal([$"You copied P1. You are now {Text.WithArticle(copied)}."], cut.RevealLines());
        cut.Press("Got it");

        if (def.MovesCards)
        {
            // The original goes first; the Mimic sees a decoy until then.
            Assert.True(t.View.Prompt!.IsDecoy);
            switch (copied)
            {
                case Pickpocket:
                    t.Act(1, s => new ChoosePlayers(s, [3]));
                    t.Act(1, s => new PickpocketDecide(s, false));
                    break;
                case Meddler:
                    t.Act(1, s => new ChoosePlayers(s, [3, 4]));
                    break;
                default:
                    t.Act(1, s => new Acknowledge(s));
                    break;
            }
        }

        cut.WaitForAssertion(() => Assert.Contains($"You wake as {Text.WithArticle(copied)} (Mimic)", cut.Eyebrow()));
        var atWake = cut.RevealLines();
        ActThroughUi(cut);
        cut.WaitForAssertion(() => Assert.Contains("Done", cut.Eyebrow()));
        cut.AssertNoDuplicateLines();

        // Info roles learn on waking; everyone else learns (or is told what they did) after acting.
        switch (copied)
        {
            case Werewolf: Assert.Contains("Your fellow wolves: P1 and P2.", atWake); break;
            case Henchman: Assert.Contains("The Werewolves: P2.", atWake); break;
            case Sibling: Assert.Contains("Your Sibling: P1.", atWake); break;
            case Spy: Assert.Contains("The Werewolves: P1 and P2. They think you're one of them.", atWake); break;
            case WolfShaman: Assert.Contains("The Werewolves: P2. There's no Spy among the players.", atWake); break;
            case ApprenticeJester: Assert.Contains("Nobody was dealt the Jester.", atWake[0]); break;
            default: Assert.True(cut.RevealLines().Length > atWake.Length, "Acting should show a result."); break;
        }
    }
}

/// <summary>Day, vote and results screens.</summary>
public class DayVoteResultsUiTests
{
    [Fact]
    public void Day_shows_nothing_secret_until_you_slide()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        t.Start();
        t.SkipTo(Seer);
        t.Act(0, s => new ChoosePlayers(s, [1]));
        t.ToDay();
        var cut = t.Render();

        Assert.Empty(cut.FindAll(".role-card"));    // the card is in the tray's upper part
        cut.OpenTray();
        Assert.Empty(cut.Find(".role-card .front").TextContent.Trim());
        Assert.Empty(cut.FindAll(".knowledge li"));

        var slider = cut.Find(".slider");
        slider.PointerDown(new() { ClientX = 0, PointerId = 1 });
        slider.PointerMove(new() { ClientX = 500, PointerId = 1 });
        Assert.Contains("Seer", cut.Find(".role-card .front").TextContent);

        slider.PointerUp(new() { ClientX = 500, PointerId = 1 });
        Assert.Empty(cut.Find(".role-card .front").TextContent.Trim());

        // What you know is behind the ? button.
        Assert.Empty(cut.FindAll(".knowledge li"));
        cut.Find("button.tray-icon[aria-label=\"What you know\"]").Click();
        Assert.Equal(["You were dealt the Seer.", "P1's card: Werewolf."],
            cut.FindAll(".knowledge li").Select(l => l.TextContent.Trim()));
    }

    [Fact]
    public void Anyone_can_ask_to_vote_now_and_it_starts_when_everyone_has()
    {
        using var t = new Table(1, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        t.Start();
        t.ToDay();
        var cut = t.Render();

        cut.Press("Vote now");
        Assert.Equal(["Ready"], t.Client.Calls);
        Assert.Equal(RoomPhase.Day, t.View.Phase);
        Assert.Contains("1 / 3", cut.FindAll("button").Single(b => b.HasAttribute("disabled")).TextContent);
        Assert.False(cut.HasButton("Start now"));                    // only the host can skip the wait

        Assert.Null(t.Room.Ready(t.Ids[0]));
        Assert.Null(t.Room.Ready(t.Ids[2]));
        t.Client.Sync();
        Assert.Equal(RoomPhase.Voting, t.View.Phase);
    }

    [Fact]
    public void Vote_offers_everyone_but_you_plus_no_one_and_locks()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        t.Start();
        t.ToDay();
        var cut = t.Render();
        cut.Press("Vote now");
        cut.Press("Start now");

        Assert.Equal(["P1", "P2", "No one"], cut.FindAll(".choice").Select(c => c.TextContent.Trim()));
        Assert.True(cut.Button("Lock my vote").HasAttribute("disabled"));
        cut.FindAll(".choice").Single(c => c.TextContent.Trim() == "P1").Click();
        cut.Press("Lock my vote");
        Assert.Contains("Locked in", cut.Markup);
        Assert.All(cut.FindAll(".choice"), c => Assert.True(c.HasAttribute("disabled")));
    }

    [Fact]
    public void Results_show_every_player_and_what_you_knew()
    {
        using var t = new Table(0, Pickpocket, Werewolf, Villager, Villager, Villager, Seer);
        t.Start();
        t.SkipTo(Pickpocket);
        t.Act(0, s => new ChoosePlayers(s, [1]));
        t.Act(0, s => new PickpocketDecide(s, true));
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        t.Act(0, s => new SelectVote(s, VoteChoice.For(2)));
        t.Act(1, s => new SelectVote(s, VoteChoice.For(2)));
        t.Act(2, s => new SelectVote(s, VoteChoice.For(0)));
        foreach (var seat in new[] { 0, 1, 2 }) t.Act(seat, s => new LockVote(s));

        var cut = t.Render();
        Assert.Equal("You won", cut.HudTitle());
        Assert.Equal("The werewolves win.", cut.Instruction());
        cut.OpenTray();
        Assert.Equal(3, cut.FindAll(".result-row").Count);
        var mine = cut.FindAll(".result-row")[0];
        Assert.Contains("Pickpocket", mine.TextContent);
        Assert.Contains("Werewolf", mine.TextContent);
        Assert.Equal(["You were dealt the Pickpocket.", "P1's card: Werewolf.", "You swapped cards with P1."],
            cut.FindAll(".knowledge li").Select(l => l.TextContent.Trim()));
    }

    [Fact]
    public void Every_private_event_has_wording()
    {
        // Play many random games and make sure the phone can describe everything a player learns.
        for (ulong seed = 0; seed < 300; seed++)
        {
            var setup = new GameSetup(["A", "B", "C", "D", "E", "F", "G", "H", "I", "J"], Presets.ForPlayers(10)!.Roster);
            var game = RandomBot.PlayRandomGame(setup, seed, seed + 1);
            for (var seat = 0; seat < game.PlayerCount; seat++)
                foreach (var e in Review.WhatTheyKnew(game, seat))
                    Assert.False(string.IsNullOrWhiteSpace(Text.Describe(e, setup.Players, seat)), $"No wording for {e}");
        }
    }
}
