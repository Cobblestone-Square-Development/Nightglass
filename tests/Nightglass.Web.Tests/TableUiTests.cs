using Bunit;
using Nightglass.Contracts;
using Nightglass.Engine;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>The shared table screen (TV): public information only, and the dawn reveal.</summary>
public class TableUiTests
{
    [Fact]
    public void Lobby_shows_the_join_qr_code_and_players()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        var cut = t.RenderTable();
        Assert.Equal("/qr/TEST.svg", cut.Find("img.qr").GetAttribute("src"));
        Assert.Equal("TEST", cut.Find(".big-code").TextContent.Trim());
        Assert.Equal(["P0", "P1", "P2"], cut.FindAll(".seat-name").Select(s => s.TextContent.Trim()));
    }

    [Fact]
    public void Night_shows_the_step_but_nothing_private()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        t.Start();
        t.SkipTo(Seer);
        t.Act(0, s => new ChoosePlayers(s, [1]));
        var cut = t.RenderTable();

        Assert.Equal("The Seer wakes", cut.Find(".table-night h1").TextContent.Trim());
        Assert.Equal("Night · 2 of 3", cut.Find(".table-night .eyebrow").TextContent.Trim());
        Assert.Empty(cut.FindAll(".reveal-line"));
        Assert.DoesNotContain("card:", cut.Markup); // no "P1's card: Werewolf"
        Assert.Null(t.Client.Table!.Result);
    }

    [Fact]
    public void Vote_shows_who_has_locked_but_not_how()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        t.Start();
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        t.Act(1, s => new SelectVote(s, VoteChoice.For(0)));
        t.Act(1, s => new LockVote(s));
        t.Client.AsTable = true;
        t.Client.Sync();
        var cut = t.RenderTable();

        Assert.Equal(["P1"], cut.FindAll(".seat.locked .seat-name").Select(s => s.TextContent.Trim()));
        Assert.Contains("1 of 3 locked in", cut.Markup);
        Assert.DoesNotContain("→", cut.Markup);
    }

    [Fact]
    public void Dawn_reveal_shows_votes_deaths_hunter_chain_verdict_and_cards()
    {
        // P0 Hunter, P1 Werewolf, P2 Villager, P3 Villager.
        using var t = new Table(0, Hunter, Werewolf, Villager, Villager, Seer, Meddler, Villager);
        t.Start();
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        int[] targets = [1, 0, 0, 0];
        for (var seat = 0; seat < 4; seat++)
        {
            var target = targets[seat];
            t.Act(seat, s => new SelectVote(s, VoteChoice.For(target)));
            t.Act(seat, s => new LockVote(s));
        }

        var cut = t.RenderTable();
        cut.Find(".skip").Click();

        Assert.Equal(4, cut.FindAll(".vote-line.shown").Count);
        Assert.Equal("P1 → P0", Normalize(cut.FindAll(".vote-line")[1].TextContent));
        var deaths = cut.FindAll(".death").Select(d => Normalize(d.TextContent)).ToList();
        Assert.Equal(2, deaths.Count);
        Assert.StartsWith("☠ P0 dies and was Hunter", deaths[0]);
        Assert.StartsWith("☠ P1 is taken down by the Hunter, P0 and was Werewolf", deaths[1]);
        Assert.Equal("The village wins.", cut.Find(".table-verdict").TextContent.Trim());
        Assert.Equal(5, cut.FindAll(".final-card").Count); // 4 players + center
        Assert.Empty(cut.FindAll(".skip"));
    }

    [Fact]
    public void Dawn_reveal_plays_beat_by_beat()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        t.Start();
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        Assert.Null(t.Room.Act(t.Ids[0], s => new SelectVote(s, VoteChoice.NoOne)));
        t.Advance(20); // vote timer closes
        var cut = t.RenderTable();

        Assert.Empty(cut.FindAll(".vote-line.shown"));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".vote-line.shown")), TimeSpan.FromSeconds(3));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".table-verdict")), TimeSpan.FromSeconds(10));
        Assert.Contains("Nobody dies.", cut.Markup);
    }

    private static string Normalize(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
