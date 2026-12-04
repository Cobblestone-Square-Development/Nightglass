using Bunit;
using Nightglass.Contracts;
using Nightglass.Engine;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>Classic Werewolf on a phone: your own question over the table (or the victim, for a Werewolf), the news by day.</summary>
public class ClassicUiTests
{
    // Four players; in the classic game P0 is the Werewolf. (The one-night deal only sets up the lobby.)
    private static Table Classic(int me)
    {
        var t = new Table(me, Werewolf, Villager, Seer, Villager, Werewolf, Villager, Villager);
        Assert.Null(t.Room.SetMode(t.Host, GameMode.Classic));
        t.Room.ClassicFactory = (names, seed) => ClassicGame.CreateWithDeal(names, [Werewolf, Villager, Villager, Villager], seed);
        t.Start();
        return t;
    }

    [Fact]
    public void A_villager_answers_the_night_question_written_over_the_table()
    {
        using var t = Classic(1);
        var cut = t.Render();

        Assert.Contains(cut.HudTitle(), ClassicQuestions.All);
        Assert.Equal(["P0", "P2", "P3"], cut.Choices());
        Assert.DoesNotContain("victim", cut.Eyebrow());

        Assert.True(cut.Button("Submit").HasAttribute("disabled"));
        cut.Choose("P2");
        Assert.Empty(t.Client.Calls);                        // a tap only picks
        cut.Button("Submit").Click();
        Assert.Equal(["Suspect"], t.Client.Calls);
        cut.Render();
        Assert.Equal(["P2"], cut.FindAll(".choice.selected").Select(c => c.TextContent.Trim()));
        Assert.True(cut.HasButton("Waiting for other players"));
    }

    [Fact]
    public void The_choosing_werewolf_picks_then_confirms_the_kill()
    {
        using var t = Classic(0);
        Assert.Equal(0, t.View.Classic!.WolfChooser);
        var cut = t.Render();

        Assert.Equal("Choose who to kill", cut.HudTitle());
        Assert.Equal(["P1", "P2", "P3"], cut.Choices());
        Assert.Contains("your-turn", cut.Find(".table-tray").ClassName);
        cut.Choose("P2");
        Assert.Empty(t.Client.Calls);                       // a tap only picks
        cut.Button("Kill P2").Click();
        Assert.Equal(["ChoosePlayers"], t.Client.Calls);
        cut.Render();
        Assert.Equal("You're killing P2", cut.HudTitle());
        Assert.False(cut.HasButton("Kill P2"));
        Assert.DoesNotContain("your-turn", cut.Find(".table-tray").ClassName);
    }

    [Fact]
    public void Only_one_werewolf_chooses_and_the_others_see_who()
    {
        var t = new Table(1, Werewolf, Villager, Seer, Villager, Werewolf, Villager, Villager);
        Assert.Null(t.Room.SetMode(t.Host, GameMode.Classic));
        t.Room.ClassicFactory = (names, seed) => ClassicGame.CreateWithDeal(names, [Werewolf, Werewolf, Villager, Villager], seed);
        t.Start();
        using var _ = t;
        var chooser = t.View.Classic!.WolfChooser!.Value;
        var other = 1 - chooser;
        var otherView = t.Room.ViewFor(t.Ids[other]).Classic!;
        Assert.Equal(chooser, otherView.WolfChooser);
        Assert.Null(t.Room.ViewFor(t.Ids[2]).Classic!.WolfChooser);   // villagers never learn it
        Assert.NotNull(t.Room.Act(t.Ids[other], s => new ChoosePlayers(s, [2])));
        Assert.Null(t.Room.Act(t.Ids[chooser], s => new ChoosePlayers(s, [3])));
        Assert.Equal([new WolfPick(chooser, 3)], t.Room.ViewFor(t.Ids[other]).Classic!.WolfPicks);
    }

    [Fact]
    public void Villagers_each_get_their_own_question()
    {
        using var t = Classic(1);
        var mine = t.Render().HudTitle();
        var theirs = t.Room.ViewFor(t.Ids[2]).Classic!.Question;
        Assert.Contains(mine, ClassicQuestions.All);
        Assert.NotEqual(mine, theirs);
        Assert.Null(t.Room.ViewFor(t.Ids[0]).Classic!.Question);   // the Werewolf has none
    }

    [Fact]
    public void Day_says_who_the_werewolves_killed_and_nothing_else()
    {
        using var t = Classic(1);
        var question = t.View.Classic!.Question!;
        foreach (var id in t.Ids.Skip(1)) Assert.Null(t.Room.Act(id, s => new NameSuspect(s, s == 3 ? 2 : 3)));
        Assert.Null(t.Room.Act(t.Ids[0], s => new ChoosePlayers(s, [2])));
        t.Advance(12);
        var cut = t.Render();

        Assert.Equal(RoomPhase.Day, t.View.Phase);
        Assert.Equal("It's daytime", cut.HudTitle());
        Assert.Equal("The Werewolves killed P2", cut.Instruction());
        Assert.DoesNotContain(question, cut.Markup);            // the questions are for talking over, not for the screen
    }

    [Fact]
    public void Dawn_plays_the_kill_over_the_victims_hidden_card()
    {
        using var t = Classic(1);
        foreach (var id in t.Ids.Skip(1)) Assert.Null(t.Room.Act(id, s => new NameSuspect(s, s == 3 ? 2 : 3)));
        Assert.Null(t.Room.Act(t.Ids[0], s => new ChoosePlayers(s, [2])));
        t.Advance(12);
        var cut = t.Render();

        Assert.Equal("The night is over", cut.Find(".reveal-show h2").TextContent.Trim());
        cut.Find(".reveal-next").Click();
        Assert.Equal("The Werewolves killed P2", cut.Find(".reveal-show h2").TextContent.Trim());
        Assert.Single(cut.FindAll(".kill-card .kill-claw path:nth-child(3)"));
        Assert.Empty(cut.FindAll(".reveal-card-face"));         // their card stays face down
    }
}

/// <summary>A new round shows only your card, a slider to see it and Continue, until everyone is ready; the i button explains the moment.</summary>
public class CardFirstUiTests
{
    [Fact]
    public void A_round_starts_with_only_the_card_and_continue()
    {
        using var t = new Table(0, Werewolf, Villager, Werewolf, Seer, Villager, Villager);
        t.Start(ready: false);
        var cut = t.Render();

        Assert.Equal(RoomPhase.Reveal, t.View.Phase);
        Assert.NotEmpty(cut.FindAll(".slider"));
        Assert.Empty(cut.FindAll(".choice"));
        Assert.Empty(cut.FindAll(".hud-title"));

        cut.Find("button.deal-continue").Click();
        Assert.Equal(["Ready"], t.Client.Calls);
        Assert.Equal(RoomPhase.Reveal, t.View.Phase);           // the others haven't looked yet
        Assert.Empty(cut.FindAll("button.deal-continue"));

        foreach (var id in t.Ids.Skip(1)) Assert.Null(t.Room.Ready(id));
        t.Client.Sync();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".choice")));
        Assert.Equal("The Werewolves wake", cut.HudTitle());
    }

    [Fact]
    public void How_to_play_says_what_to_do_now()
    {
        using var t = new Table(1, Werewolf, Villager, Werewolf, Seer, Villager, Villager);
        t.Start();
        var cut = t.Render();

        cut.OpenMenu("How to play");
        Assert.Contains("keep tapping your screen", cut.Find(".guide-now").TextContent);
        Assert.NotEmpty(cut.FindAll(".guide-steps li"));
    }
}
