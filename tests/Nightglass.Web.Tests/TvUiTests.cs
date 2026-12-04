using Bunit;
using Nightglass.Contracts;
using Nightglass.Web.Pages;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>The /tv page and pairing from the host's lobby.</summary>
public class TvUiTests
{
    [Fact]
    public void Unpaired_tv_shows_its_code_and_instructions()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        var cut = t.Render<TvPage>();
        t.Client.ShowScreen(new ScreenView("4821", null, null), withTable: false);

        cut.WaitForAssertion(() => Assert.Equal("4 8 2 1", cut.Find(".pair-code").TextContent.Trim()));
        Assert.Contains("Show on a TV", cut.Markup);
    }

    [Fact]
    public void Paired_tv_waits_then_shows_the_hosts_room()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        var cut = t.Render<TvPage>();
        t.Client.ShowScreen(new ScreenView(null, "owner-id-0123456789012", null), withTable: false);
        cut.WaitForAssertion(() => Assert.Contains("Waiting for a game", cut.Markup));

        t.Client.ShowScreen(new ScreenView(null, "owner-id-0123456789012", "TEST"), withTable: true);
        cut.WaitForAssertion(() => Assert.Equal("TEST", cut.Find(".big-code").TextContent.Trim()));
    }

    [Fact]
    public void Host_phone_announces_its_room_to_paired_tvs()
    {
        using var t = new Table(0, Seer, Werewolf, Villager, Villager, Villager, Meddler);
        var cut = t.Render();
        Assert.Contains(HubMethods.ShowOnScreens, t.Client.Background);
        cut.OpenParty();
        Assert.Contains("Show the table on a TV", cut.Find(".tv-pair summary").TextContent);
    }
}
