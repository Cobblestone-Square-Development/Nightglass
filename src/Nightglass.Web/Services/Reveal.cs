using Nightglass.Contracts;
using Nightglass.Engine;

namespace Nightglass.Web.Services;

public enum BeatKind { Title, Tally, Card, Win, Kill }

/// <summary>A vote tally row: "Cleo · 3 · Ada, Dev, Elif". Top rows are the ones voted out.</summary>
public sealed record TallyRow(string Label, int Count, string Voters, bool Top);

/// <summary>
/// One beat of the build-up after a vote: a line ("The vote is over"), the tally, a card turned over ("Cleo was…"
/// then the role), who won, or the night's victim (their card, still face down, clawed). A line and the victim move on
/// by themselves after <paramref name="Ms"/>; the others wait for ›.
/// </summary>
public sealed record RevealBeat(
    BeatKind Kind, string Title, string? Sub = null, IReadOnlyList<TallyRow>? Tally = null, RoleId? Role = null,
    string? Team = null, int Ms = 3000, int Seat = 0);

/// <summary>Builds the beats shown after a vote, before handing back to the table.</summary>
public static class Reveal
{
    /// <summary>The end of a game: the last vote (or the last night's kill), each death with its card, then who won.</summary>
    public static IReadOnlyList<RevealBeat> ForResult(ResultInfo r, IReadOnlyList<string> names, ClassicInfo? classic)
    {
        var beats = new List<RevealBeat>();
        if (classic is not null)
        {
            var last = classic.Deaths.LastOrDefault();
            if (last is { ByVote: false })
            {
                // The game ended in the night.
                beats.Add(new(BeatKind.Title, "The night is over"));
                beats.Add(new(BeatKind.Title, $"The Werewolves killed {names[last.Seat]}"));
                beats.Add(CardBeat(r, last.Seat, names, oneNight: false));
            }
            else
            {
                beats.Add(new(BeatKind.Title, "The vote is over"));
                if (classic.LastVote is { } v) beats.Add(TallyBeat(v.Votes, v.Out is { } o ? [o] : [], names));
                if (last is { ByVote: true } && classic.LastVote?.Out == last.Seat) beats.Add(CardBeat(r, last.Seat, names, oneNight: false));
            }
        }
        else
        {
            var voted = r.Deaths.Where(d => d.Cause == DeathCause.Vote).Select(d => d.Seat).ToList();
            beats.Add(new(BeatKind.Title, "The vote is over"));
            beats.Add(TallyBeat(r.Table.Select(t => t.Vote).ToList(), voted, names));
            foreach (var fate in Text.Fates(r.Deaths, r.Saves))
            {
                switch (fate)
                {
                    case PlayerDied { Cause: DeathCause.Vote } d:
                        beats.Add(CardBeat(r, d.Seat, names, oneNight: true));
                        break;
                    case PlayerDied d:
                        beats.Add(new(BeatKind.Title, Text.Fate(d, names)));
                        beats.Add(CardBeat(r, d.Seat, names, oneNight: true));
                        break;
                    case PlayerSaved s:
                        beats.Add(new(BeatKind.Title, $"{names[s.Seat]} would have died", $"The Protector, {names[s.Protector]}, saved them."));
                        break;
                }
            }
        }
        beats.Add(WinBeat(r.Outcome, names));
        return beats;
    }

    /// <summary>A classic dawn, mid-game: the night is over, then who the Werewolves killed (their card stays hidden), or nobody.</summary>
    public static IReadOnlyList<RevealBeat> ForClassicDawn(ClassicDawn d, IReadOnlyList<string> names)
    {
        var beats = new List<RevealBeat> { new(BeatKind.Title, "The night is over") };
        beats.Add(d.Killed is { } seat
            ? new(BeatKind.Kill, $"The Werewolves killed {names[seat]}", "Their card stays hidden until the end.", Ms: 4600, Seat: seat)
            : new(BeatKind.Title, "Nobody was killed"));
        return beats;
    }

    /// <summary>A classic day's vote, mid-game: the tally, then who's out (their card stays hidden), or the revote.</summary>
    public static IReadOnlyList<RevealBeat> ForClassicVote(ClassicVote v, IReadOnlyList<string> names)
    {
        var beats = new List<RevealBeat> { new(BeatKind.Title, "The vote is over"), TallyBeat(v.Votes, v.Out is { } o ? [o] : v.Tied, names) };
        if (v.Out is { } seat)
            beats.Add(new(BeatKind.Title, $"{names[seat]} is out", "Their card stays hidden until the end."));
        else if (v.Tied.Count > 0)
            beats.Add(new(BeatKind.Title, "It's a tie", $"Vote again: {Text.List(v.Tied.Select(s => names[s]))}."));
        return beats;
    }

    private static RevealBeat TallyBeat(IReadOnlyList<VoteChoice> votes, IReadOnlyList<int> top, IReadOnlyList<string> names)
    {
        var rows = votes.Select((v, seat) => (v, seat))
            .Where(x => x.v.Kind != VoteKind.Abstain)
            .GroupBy(x => x.v.Kind == VoteKind.NoOne ? -1 : x.v.Seat)
            .Select(g => new TallyRow(
                g.Key < 0 ? "No one" : names[g.Key], g.Count(), Text.List(g.Select(x => names[x.seat])), g.Key >= 0 && top.Contains(g.Key)))
            .OrderByDescending(t => t.Top).ThenByDescending(t => t.Count).ThenBy(t => t.Label == "No one")
            .ToList();
        var title = top.Count switch
        {
            0 when rows.Count == 0 => "Nobody voted",
            0 => "Nobody was voted out",
            _ => $"The players voted to kill {Text.List(top.Select(s => names[s]))}",
        };
        return new(BeatKind.Tally, title, Tally: rows, Ms: 3600);
    }

    private static RevealBeat CardBeat(ResultInfo r, int seat, IReadOnlyList<string> names, bool oneNight)
    {
        var row = r.Table[seat];
        string? sub = oneNight && row.Starting != row.Final
            ? $"{names[seat]} was dealt {Text.WithArticle(row.Starting)}. Cards moved in the night."
            : null;
        return new(BeatKind.Card, $"{names[seat]} was", sub, Role: row.Final, Team: Text.TeamClass(row.Final), Ms: 3800, Seat: seat);
    }

    private static RevealBeat WinBeat(Outcome o, IReadOnlyList<string> names)
    {
        var team = o.WinningTeams.Contains(Team.Village) ? "team-village" : o.WinningTeams.Contains(Team.Wolves) ? "team-wolves" : "team-solo";
        var who = o.Winners.Count == 0 ? null : string.Join(" · ", o.Winners.Select(s => names[s]));
        return new(BeatKind.Win, Text.Winners(o), who, Team: team, Ms: 3200);
    }
}
