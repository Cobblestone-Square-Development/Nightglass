using Bunit;
using Nightglass.Contracts;
using Nightglass.Engine;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>One test per role: what the phone shows during that role's step, and what it shows after acting.</summary>
public class NightUiTests
{
    // Deals are: players in seat order (P0, P1, ...), then 3 center cards. The phone under test is seat "me".

    [Fact]
    public void Paired_werewolves_see_each_other_and_tap_a_center_card_blind()
    {
        using var t = new Table(0, Werewolf, Villager, Werewolf, Seer, Villager, Villager);
        t.Start();
        var cut = t.Render();

        Assert.Contains("fellow wolves", cut.Instruction());
        Assert.Equal(["Your fellow wolf: P2."], cut.RevealLines());
        Assert.Equal(["1", "2", "3"], cut.Choices());
        Assert.False(cut.HasButton("Skip my action"));

        cut.Choose("2");
        cut.Press("Confirm");
        Assert.Equal(["ChooseCenter"], t.Client.Calls);
        Assert.Equal(["Your fellow wolf: P2."], cut.RevealLines()); // nothing new: the tap was blind
        Assert.Contains("No center card for you", cut.Find(".blind-note").TextContent);
        Assert.Contains("Done", cut.Eyebrow());
    }

    [Fact]
    public void Lone_werewolf_looks_at_a_center_card()
    {
        using var t = new Table(0, Werewolf, Villager, Seer, Villager, Werewolf, Meddler);
        t.Start();
        var cut = t.Render();

        Assert.Contains("only Werewolf", cut.Instruction());
        Assert.Equal(["You are the only Werewolf."], cut.RevealLines());
        cut.Choose("3");
        cut.Press("Confirm");
        Assert.Equal(["You are the only Werewolf.", "Center card 3: Meddler."], cut.RevealLines());
    }

    [Fact]
    public void Not_your_turn_says_so_over_the_table_and_leaves_the_bar_empty()
    {
        using var t = new Table(1, Werewolf, Villager, Werewolf, Seer, Villager, Villager);
        t.Start();
        var cut = t.Render();

        Assert.Equal("Not your turn", cut.HudTitle());
        Assert.Equal("", cut.Instruction());               // just the title
        Assert.Empty(cut.FindAll(".table-hud .steps"));
        Assert.DoesNotContain("your-turn", cut.Find(".table-tray").ClassName);
        Assert.Empty(cut.Choices());
        Assert.Empty(cut.RevealLines());
        Assert.False(cut.HasButton("Confirm"));
        Assert.Empty(t.Client.Calls);
    }

    [Fact]
    public void Henchman_sees_the_wolves()
    {
        using var t = new Table(1, Werewolf, Henchman, Werewolf, Villager, Seer, Villager);
        t.Start();
        t.SkipTo(Henchman);
        var cut = t.Render();

        Assert.Equal(["The Werewolves: P0 and P2."], cut.RevealLines());
        cut.Press("Got it");
        Assert.Equal(["Acknowledge"], t.Client.Calls);
        Assert.Contains("Done", cut.Eyebrow());
    }

    [Fact]
    public void Siblings_see_each_other()
    {
        using var t = new Table(0, Sibling, Werewolf, Sibling, Villager, Seer, Villager);
        t.Start();
        t.SkipTo(Sibling);
        var cut = t.Render();
        Assert.Equal(["Your Sibling: P2."], cut.RevealLines());
        cut.Press("Got it");
    }

    [Fact]
    public void Seer_chooses_another_player_and_sees_one_line()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        t.Start();
        t.SkipTo(Seer);
        var cut = t.Render();

        Assert.Equal(["P1", "P2"], cut.Choices()); // never yourself
        Assert.True(cut.Button("Confirm").HasAttribute("disabled"));
        cut.Choose("P1");
        cut.Press("Confirm");
        Assert.Equal(["P1's card: Werewolf."], cut.RevealLines());
    }

    [Fact]
    public void Seer_can_skip()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        t.Start();
        t.SkipTo(Seer);
        var cut = t.Render();
        cut.Press("Skip my action");
        Assert.Equal(["You chose not to act."], cut.RevealLines());
    }

    [Fact]
    public void Gravedigger_sees_two_center_cards()
    {
        using var t = new Table(0, Gravedigger, Werewolf, Villager, Seer, Meddler, Villager);
        t.Start();
        t.SkipTo(Gravedigger);
        var cut = t.Render();

        cut.Choose("1");
        Assert.True(cut.Button("Confirm").HasAttribute("disabled"));
        cut.Choose("2");
        cut.Press("Confirm");
        Assert.Equal(["Center card 1: Seer.", "Center card 2: Meddler."], cut.RevealLines());
    }

    [Fact]
    public void Pickpocket_sees_the_card_once_then_takes_it()
    {
        using var t = new Table(0, Pickpocket, Werewolf, Villager, Villager, Villager, Seer);
        t.Start();
        t.SkipTo(Pickpocket);
        var cut = t.Render();

        cut.Choose("P1");
        cut.Press("Confirm");
        Assert.Equal(["P1's card: Werewolf."], cut.RevealLines()); // once, not twice
        Assert.Contains("Take their card", cut.Instruction());

        cut.Press("Take it");
        Assert.Equal(["P1's card: Werewolf.", "You swapped cards with P1."], cut.RevealLines());
        cut.AssertNoDuplicateLines();
    }

    [Fact]
    public void Pickpocket_may_keep_their_card()
    {
        using var t = new Table(0, Pickpocket, Werewolf, Villager, Villager, Villager, Seer);
        t.Start();
        t.SkipTo(Pickpocket);
        var cut = t.Render();
        cut.Choose("P2");
        cut.Press("Confirm");
        cut.Press("Keep mine");
        Assert.Equal(["P2's card: Villager.", "You kept your own card."], cut.RevealLines());
    }

    [Fact]
    public void Meddler_swaps_two_others()
    {
        using var t = new Table(0, Meddler, Werewolf, Seer, Villager, Villager, Villager);
        t.Start();
        t.SkipTo(Meddler);
        var cut = t.Render();

        Assert.Equal(["P1", "P2"], cut.Choices());
        cut.Choose("P1", "P2");
        cut.Press("Confirm");
        Assert.Equal(["You swapped P1's and P2's cards."], cut.RevealLines());
    }

    [Fact]
    public void Sleepwalker_taps_to_sleepwalk()
    {
        using var t = new Table(0, Sleepwalker, Werewolf, Seer, Villager, Villager, Villager);
        t.Start();
        t.SkipTo(Sleepwalker);
        var cut = t.Render();
        cut.Press("Sleepwalk");
        Assert.Equal(["You sleepwalked. Your card swapped with someone's."], cut.RevealLines());
    }

    [Fact]
    public void Night_watch_may_look_at_their_own_card()
    {
        using var t = new Table(0, NightWatch, Werewolf, Meddler, Villager, Villager, Villager);
        t.Start();
        t.SkipTo(Meddler);
        t.Act(2, s => new ChoosePlayers(s, [0, 1]));
        t.SkipTo(NightWatch);
        var cut = t.Render();

        Assert.Equal(["You", "P1", "P2"], cut.Choices());
        cut.Choose("You");
        cut.Press("Confirm");
        Assert.Equal(["Your card: Werewolf."], cut.RevealLines());
    }

    [Fact]
    public void Night_order_lists_the_roles_and_marks_the_one_awake()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        t.Start();
        var cut = t.Render();
        Assert.Equal("The Werewolves wake", cut.HudTitle());
        cut.Find("button.menu-btn").Click();
        Assert.Equal("Werewolf", cut.Find(".menu-badge").TextContent.Trim());
        cut.FindAll(".menu-item").Single(b => b.TextContent.Contains("Night order")).Click();
        Assert.Equal(["Werewolves", "Seer", "Meddler"], cut.FindAll(".night-order .link-role").Select(e => e.TextContent.Trim()));
        Assert.Equal("now", cut.FindAll(".night-order li")[0].ClassName);
    }

    [Fact]
    public void Seer_result_stays_up_after_the_step_moves_on_until_read()
    {
        // Seer, then Meddler: the Seer acts late, so the step advances the moment after the result arrives.
        using var t = new Table(0, Seer, Werewolf, Meddler, Villager, Villager, Villager);
        t.Start();
        t.SkipTo(Seer);
        var cut = t.Render();
        t.Advance(10);

        cut.Choose("P1");
        cut.Press("Confirm");
        t.Advance(0.5);
        Assert.Equal(Meddler, t.View.Step?.Role);

        Assert.Equal(["P1's card: Werewolf."], cut.RevealLines());
        Assert.Contains("What you saw", cut.Eyebrow());
        Assert.Empty(cut.Choices()); // the Meddler step's decoy waits behind it

        cut.Press("Got it");
        Assert.Empty(cut.RevealLines());
        Assert.Contains("Not your turn", cut.Eyebrow());
        Assert.Single(t.Client.Calls);
    }

    [Fact]
    public void Last_step_result_is_still_shown_when_day_breaks()
    {
        using var t = new Table(0, NightWatch, Werewolf, Villager, Villager, Villager, Seer);
        t.Start();
        t.SkipTo(NightWatch);
        var cut = t.Render();
        t.Advance(10);

        cut.Choose("P1");
        cut.Press("Confirm");
        t.Advance(0.5);
        Assert.Equal(RoomPhase.Day, t.View.Phase);

        Assert.Equal(["P1's card: Werewolf."], cut.RevealLines());
        cut.Press("Got it");
        Assert.Empty(cut.RevealLines());
    }

    [Fact]
    public void Not_your_turn_stays_empty_step_after_step()
    {
        using var t = new Table(1, Werewolf, Villager, Seer, Villager, Meddler, Villager);
        t.Start();
        var cut = t.Render();
        t.SkipTo(Seer);
        Assert.Equal("Not your turn", cut.HudTitle());
        Assert.Empty(cut.Choices());
        Assert.Empty(cut.RevealLines());
        Assert.Empty(t.Client.Calls);
    }
}
