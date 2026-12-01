using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Nightglass.Contracts;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>Closing a room and leaving it, from phones and table screens.</summary>
public class CloseRoomUiTests
{
    private static Table NewTable(int me) => new(me, Seer, Werewolf, Villager, Villager, Villager, Meddler);

    private static string Location(Table t) => new Uri(t.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath;

    [Fact]
    public void Host_closes_the_room_from_the_lobby_after_confirming()
    {
        using var t = NewTable(0);
        var cut = t.Render();

        cut.OpenSettings();
        cut.FindAll("button").Single(b => b.TextContent == "Close room for everyone").Click();
        Assert.False(t.Room.Closed); // only asks first
        cut.FindAll("button").Single(b => b.TextContent == "Keep playing").Click();
        Assert.False(t.Room.Closed);

        cut.FindAll("button").Single(b => b.TextContent == "Close room for everyone").Click();
        cut.FindAll("button").Single(b => b.TextContent == "Yes, close the room").Click();

        Assert.True(t.Room.Closed);
        Assert.Contains(HubMethods.CloseRoom, t.Client.Calls);
        Assert.Null(t.Client.Session);
        Assert.Equal("/", Location(t));
    }

    [Fact]
    public void Only_the_host_sees_close_room()
    {
        using var t = NewTable(1);
        var cut = t.Render();
        cut.OpenSettings();
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent == "Close room for everyone");
        Assert.Contains(cut.FindAll("button"), b => b.TextContent == "Leave room");
    }

    [Fact]
    public void Host_can_close_the_room_in_the_middle_of_the_night()
    {
        using var t = NewTable(0);
        t.Start();
        var cut = t.Render();

        cut.OpenSettings();
        cut.FindAll("button").Single(b => b.TextContent == "Close room for everyone").Click();
        cut.FindAll("button").Single(b => b.TextContent == "Yes, close the room").Click();

        Assert.True(t.Room.Closed);
        Assert.Equal("/", Location(t));
    }

    [Fact]
    public void Other_phones_are_told_the_room_has_closed()
    {
        using var t = NewTable(1);
        t.Start();
        var cut = t.Render();

        t.Client.ShowRoomClosed("The host closed the room.");

        cut.WaitForAssertion(() => Assert.Contains("This room has closed", cut.Markup));
        Assert.Contains("The host closed the room.", cut.Markup);
        Assert.Null(t.Client.Session);
        Assert.Contains(cut.FindAll("a"), a => a.TextContent == "Back home" && a.GetAttribute("href") == "/");
    }

    [Fact]
    public void Table_screen_says_the_room_has_closed()
    {
        using var t = NewTable(0);
        var cut = t.RenderTable();
        Assert.Equal("TEST", cut.Find(".big-code").TextContent.Trim());

        t.Client.ShowRoomClosed("Everyone has left the room.");

        cut.WaitForAssertion(() => Assert.Contains("This room has closed", cut.Markup));
        Assert.Contains("Everyone has left the room.", cut.Markup);
    }

    [Fact]
    public void Players_can_leave_from_the_results_screen()
    {
        using var t = NewTable(1);
        t.Start();
        t.ToDay();
        Assert.Null(t.Room.StartVotingNow(t.Host));
        t.Advance(20);
        Assert.Equal(RoomPhase.Results, t.View.Phase);
        var cut = t.Render();

        cut.OpenSettings();
        cut.FindAll("button").Single(b => b.TextContent == "Leave room").Click();

        Assert.False(t.Room.HasMember(t.Ids[1]));
        Assert.Equal("/", Location(t));
    }
}
