using Nightglass.Contracts;
using Nightglass.Engine;

namespace Nightglass.Web.Services;

/// <summary>
/// What happened in a one-night game, as plain lines under headings: the deal, each turn of the night (with where
/// any moved card ended up), the vote, and the end. Shown on the What happened screen (web) and sent to the iOS app.
/// </summary>
public static class Story
{
    public static IReadOnlyList<StorySection> Build(ResultInfo result, IReadOnlyList<string> names)
    {
        var starting = result.Table.Select(r => r.Starting).ToList();
        var sections = new List<StorySection>();

        // The deal.
        var (players, center) = result.Frames.Count > 0
            ? (result.Frames[0].Players, result.Frames[0].Center)
            : (starting.Select((r, i) => new Card(i, r)).ToList(),
               result.Outcome.FinalCenterRoles.Select((r, i) => new Card(starting.Count + i, r)).ToList());
        var deal = players.Select((c, i) => $"{names[i]}: {Text.Name(c.Role)}").ToList();
        deal.Add($"In the center: {Text.List(center.Select(c => Text.Name(c.Role)))}");
        sections.Add(new StorySection("The deal", deal));

        // The night, turn by turn.
        var pack = result.Frames.Select(f => f.Event).OfType<WerewolvesWoke>().Select(w => w.Seat).Order().ToList();
        var turn = 0;
        RoleId? role = null;
        List<string>? lines = null;
        void Close()
        {
            if (role is not { } r || lines is null) return;
            if (lines.Count == 0)
                lines.Add(r == RoleId.Werewolf ? "Nobody had a Werewolf card. They were all in the center."
                    : $"Nobody had the {Text.Name(r)} card. It was in the center.");
            sections.Add(new StorySection($"Turn {turn} · {Short(r)}", lines));
        }
        foreach (var frame in result.Frames)
        {
            if (frame.Event is NightStepStarted s)
            {
                Close();
                turn++;
                role = s.Role;
                lines = [];
                continue;
            }
            if (lines is null) continue;
            if (Replay.Caption(frame.Event, names, starting, pack) is { } beat) lines.Add(beat.Line);
            // Where moved cards ended up.
            for (var i = 0; i < frame.Players.Count && i < players.Count; i++)
                if (frame.Players[i].Id != players[i].Id)
                    lines.Add($"→ {names[i]} now has the {Text.Name(frame.Players[i].Effective)} card.");
            for (var i = 0; i < frame.Center.Count && i < center.Count; i++)
                if (frame.Center[i].Id != center[i].Id)
                    lines.Add($"→ Center card {i + 1} is now the {Text.Name(frame.Center[i].Effective)}.");
            players = frame.Players;
            center = frame.Center;
        }
        Close();

        // The vote.
        var vote = result.Table.Select(r => r.Vote.Kind switch
        {
            VoteKind.Player => $"{r.Name} voted for {names[r.Vote.Seat]}.",
            VoteKind.NoOne => $"{r.Name} voted for No one.",
            _ => $"{r.Name} didn't vote.",
        }).ToList();
        var fates = Text.Fates(result.Deaths, result.Saves);
        if (fates.Count == 0) vote.Add("Nobody died.");
        foreach (var fate in fates)
        {
            vote.Add(Text.FateLine(fate, names) + ".");
            if (fate is PlayerDied d) vote.Add($"→ {names[d.Seat]} had the {Text.Name(result.Table[d.Seat].Final)} card.");
        }
        sections.Add(new StorySection("The vote", vote));

        sections.Add(new StorySection("The end", [Text.Winners(result.Outcome)]));
        return sections;
    }

    private static string Short(RoleId role) => role switch
    {
        RoleId.Werewolf => "Werewolves",
        RoleId.Sibling => "Siblings",
        _ => Text.Name(role),
    };
}
