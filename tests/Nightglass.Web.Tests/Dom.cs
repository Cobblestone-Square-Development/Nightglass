using AngleSharp.Dom;
using Bunit;
using Nightglass.Web.Pages;

namespace Nightglass.Web.Tests;

/// <summary>Readable queries over the rendered page.</summary>
public static class Dom
{
    public static string[] RevealLines(this IRenderedComponent<RoomPage> cut) =>
        cut.FindAll(".reveal-line").Select(e => e.TextContent.Trim()).ToArray();

    public static string Instruction(this IRenderedComponent<RoomPage> cut) =>
        cut.FindAll(".panel p.serif").Select(e => e.TextContent.Trim()).SingleOrDefault() ?? "";

    public static string Eyebrow(this IRenderedComponent<RoomPage> cut) =>
        string.Join(" | ", cut.FindAll(".panel .eyebrow").Select(e => e.TextContent.Trim()));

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
