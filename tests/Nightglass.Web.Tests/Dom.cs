using AngleSharp.Dom;
using Bunit;
using Nightglass.Web.Pages;

namespace Nightglass.Web.Tests;

/// <summary>Readable queries over the rendered page.</summary>
public static class Dom
{
    public static string[] RevealLines(this IRenderedComponent<RoomPage> cut) =>
        cut.FindAll(".reveal-line").Select(e => e.TextContent.Trim()).ToArray();

    /// <summary>What to do right now, written over the table (the line under the big title).</summary>
    public static string Instruction(this IRenderedComponent<RoomPage> cut) =>
        cut.FindAll(".table-hud .hud-sub").Select(e => e.TextContent.Trim()).SingleOrDefault() ?? "";

    /// <summary>The words over the table (title and line under it) and the bar's panel labels.</summary>
    public static string Eyebrow(this IRenderedComponent<RoomPage> cut) =>
        string.Join(" | ", cut.FindAll(".table-hud .hud-title, .table-hud .hud-sub, .panel .eyebrow").Select(e => e.TextContent.Trim()));

    /// <summary>Slide the tray up: your card, what you know, the lobby setup or the review, and the icons.</summary>
    public static void OpenTray(this IRenderedComponent<RoomPage> cut)
    {
        if (cut.FindAll(".table-tray.open").Count == 0) cut.Find(".tray-handle").Click();
    }

    /// <summary>Open one of the ☰ menu's sheets: "How to play", "Roles", "Night order" or "Party".</summary>
    public static void OpenMenu(this IRenderedComponent<RoomPage> cut, string item)
    {
        cut.Find("button.menu-btn").Click();
        cut.FindAll(".menu-item").Single(b => b.QuerySelector("span")!.TextContent.Trim() == item).Click();
    }

    /// <summary>Open the Party sheet (☰ → Party): players, invite, the host's controls, leaving.</summary>
    public static void OpenParty(this IRenderedComponent<RoomPage> cut) => cut.OpenMenu("Party");

    /// <summary>The big title written over the table.</summary>
    public static string HudTitle(this IRenderedComponent<RoomPage> cut) =>
        cut.FindAll(".table-hud .hud-title").Select(e => e.TextContent.Trim()).SingleOrDefault() ?? "";

    public static string[] Choices(this IRenderedComponent<RoomPage> cut) =>
        cut.FindAll(".panel .choice").Select(e => e.TextContent.Trim()).ToArray();

    public static void Choose(this IRenderedComponent<RoomPage> cut, params string[] labels)
    {
        foreach (var label in labels)
            cut.FindAll(".panel .choice").Single(e => e.TextContent.Trim() == label).Click();
    }

    public static IElement Button(this IRenderedComponent<RoomPage> cut, string text) =>
        cut.FindAll("button").Single(b => b.TextContent.Trim() == text);

    public static bool HasButton(this IRenderedComponent<RoomPage> cut, string text) =>
        cut.FindAll("button").Any(b => b.TextContent.Trim() == text);

    public static void Press(this IRenderedComponent<RoomPage> cut, string text) => cut.Button(text).Click();

    /// <summary>No line of text may appear twice in the results area (the Pickpocket double-row bug).</summary>
    public static void AssertNoDuplicateLines(this IRenderedComponent<RoomPage> cut)
    {
        var lines = cut.RevealLines();
        Assert.True(lines.Length == lines.Distinct().Count(), $"Duplicate result lines: {string.Join(" / ", lines)}");
    }
}
