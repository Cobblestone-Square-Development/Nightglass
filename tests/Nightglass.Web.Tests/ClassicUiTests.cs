using Bunit;
using Nightglass.Contracts;
using Nightglass.Engine;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>Classic Werewolf on a phone: the night question over the table, the answers in the tray, the news at dawn.</summary>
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

        cut.Choose("P2");
        Assert.Equal(["Suspect"], t.Client.Calls);
        Assert.Equal(["P2"], cut.FindAll(".choice.selected").Select(c => c.TextContent.Trim()));
    }

    [Fact]
    public void The_werewolf_answers_too_and_picks_a_victim_below()
    {
        using var t = Classic(0);
        var cut = t.Render();

        Assert.Contains(cut.HudTitle(), ClassicQuestions.All);
        Assert.Equal(["P1", "P2", "P3", "P1", "P2", "P3"], cut.Choices());   // the answer, then the victim
        Assert.Contains("Victim", cut.Eyebrow());
    }

    [Fact]
    public void Dawn_shows_who_died_and_the_count_for_the_question()
    {
        using var t = Classic(1);
        var question = t.View.Classic!.Question!;
        foreach (var id in t.Ids) Assert.Null(t.Room.Act(id, s => new NameSuspect(s, s == 3 ? 2 : 3)));
        Assert.Null(t.Room.Act(t.Ids[0], s => new ChoosePlayers(s, [2])));
        t.Advance(12);
        var cut = t.Render();

        Assert.Equal(RoomPhase.Day, t.View.Phase);
        Assert.Equal("P2 was killed", cut.Instruction());
        Assert.Contains(question, cut.Find(".table-tray").TextContent);
    }
}
