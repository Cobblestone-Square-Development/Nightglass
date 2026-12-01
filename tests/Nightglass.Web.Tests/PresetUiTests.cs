using Bunit;
using Nightglass.Engine;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>The lobby's roster tabs: Classic, Moonrise, Witching Hour and Custom.</summary>
public class PresetUiTests
{
    // Five players; the harness starts the room on this deal as a custom roster.
    private static readonly RoleId[] Five = [Werewolf, Werewolf, Seer, Pickpocket, Meddler, Villager, NightWatch, Henchman];

    private static string[] Tabs(IRenderedComponent<Pages.RoomPage> cut) =>
        cut.FindAll(".preset-tabs button").Select(b => b.TextContent.Trim()).ToArray();

    private static string Selected(IRenderedComponent<Pages.RoomPage> cut) =>
        cut.FindAll(".preset-tabs button").Single(b => b.GetAttribute("aria-selected") == "true").TextContent.Trim();

    [Fact]
    public void Host_picks_a_preset_and_the_roster_follows_it()
    {
        using var t = new Table(0, Five);
        var cut = t.Render();
        cut.OpenTray();
        Assert.Equal(["Classic", "Moonrise", "Witching Hour", "Custom"], Tabs(cut));
        Assert.Equal("Custom", Selected(cut));

        cut.FindAll(".preset-tabs button").Single(b => b.TextContent.Trim() == "Witching Hour").Click();
        Assert.Equal(["SetPreset"], t.Client.Calls);
        Assert.Equal("Witching Hour", Selected(cut));
        Assert.Equal(Presets.WitchingHour.For(5)!.Roster, t.View.Roster);
        Assert.Contains("Witching Hour.", cut.Find(".preset-blurb").TextContent);
        Assert.Empty(cut.FindAll("button[aria-label^=\"Add \"]")); // no editor for a preset
        Assert.Empty(cut.FindAll(".banner"));
    }

    [Fact]
    public void Custom_starts_from_the_current_preset()
    {
        using var t = new Table(0, Five);
        var cut = t.Render();
        cut.OpenTray();
        cut.FindAll(".preset-tabs button").Single(b => b.TextContent.Trim() == "Moonrise").Click();
        cut.FindAll(".preset-tabs button").Single(b => b.TextContent.Trim() == "Custom").Click();

        Assert.Equal("Custom", Selected(cut));
        Assert.Equal(Presets.Moonrise.For(5)!.Roster, t.View.Roster);
        Assert.Empty(cut.FindAll(".preset-blurb"));
        Assert.NotEmpty(cut.FindAll("button[aria-label^=\"Add \"]"));
    }

    [Fact]
    public void Everyone_sees_which_preset_is_in_play()
    {
        using var t = new Table(1, Five);
        Assert.Null(t.Room.SetPreset(t.Host, "moonrise"));
        var cut = t.Render();
        cut.OpenTray();
        Assert.Empty(cut.FindAll(".preset-tabs")); // only the host chooses
        Assert.StartsWith("Moonrise.", cut.Find(".preset-blurb").TextContent.Trim());
    }
}
