using Nightglass.Contracts;
using Nightglass.Engine;

namespace Nightglass.Web.Services;

/// <summary>One beat of the night replay: a one-line caption of what happened, and where every card is afterwards.</summary>
public sealed record ReplayStep(
    string Heading,
    string Line,
    IReadOnlyList<Card> Players,
    IReadOnlyList<Card> Center,
    IReadOnlySet<SlotRef> Looked,
    IReadOnlySet<SlotRef> Moved,
    int? Actor);

/// <summary>Builds the replay from the finished game's night frames.</summary>
public static class Replay
{
    public static IReadOnlyList<ReplayStep> Build(ResultInfo result, IReadOnlyList<string> names)
    {
        var starting = result.Table.Select(r => r.Starting).ToList();
        var steps = new List<ReplayStep>();
        var none = new HashSet<SlotRef>();

        // The deal: cards as they were before anyone woke.
        var (players, center) = result.Frames.Count > 0
            ? (result.Frames[0].Players, result.Frames[0].Center)
            : (starting.Select((r, i) => new Card(i, r)).ToList(),
               result.Outcome.FinalCenterRoles.Select((r, i) => new Card(starting.Count + i, r)).ToList());
        steps.Add(new ReplayStep("The deal", "Everyone gets a card. Three go to the center.", players, center, none, none, null));

        var heading = "Night";
        foreach (var frame in result.Frames)
        {
            if (frame.Event is NightStepStarted s)
            {
                heading = Text.StepTitle(s.Role);
                continue;
            }
            if (Caption(frame.Event, names, starting) is not { } beat) continue;
            steps.Add(new ReplayStep(heading, beat.Line, frame.Players, frame.Center, beat.Looked, beat.Moved, beat.Actor));
            players = frame.Players;
            center = frame.Center;
        }

        var deaths = result.Deaths.Count == 0
            ? "Nobody died."
            : Text.List(result.Deaths.Select(d => names[d.Seat])) + " died.";
        steps.Add(new ReplayStep("Dawn", $"These are the final cards. {deaths} {Text.Winners(result.Outcome.WinningTeams)}",
            players, center, none, none, null));
        return steps;
    }

    private sealed record Beat(string Line, IReadOnlySet<SlotRef> Looked, IReadOnlySet<SlotRef> Moved, int Actor);

    /// <summary>Third-person caption text for the review (on-screen text only, no audio) (everything is visible once the game is over).</summary>
    private static Beat? Caption(GameEvent e, IReadOnlyList<string> names, IReadOnlyList<RoleId> starting)
    {
        string Who(int seat, RoleId actingAs) =>
            starting[seat] == RoleId.Mimic && actingAs != RoleId.Mimic
                ? $"{names[seat]} (Mimic, as {Text.Name(actingAs)})"
                : $"{names[seat]} ({Text.Name(actingAs)})";

        string Card(SlotRef slot, int actor) =>
            slot.Kind == SlotKind.Center ? $"center card {slot.Index + 1}"
            : slot.Index == actor ? "their own card"
            : $"{names[slot.Index]}'s card";

        static HashSet<SlotRef> Set(params SlotRef[] slots) => [.. slots];
        HashSet<SlotRef> none = [];

        switch (e)
        {
            case MimicCopied m:
                return new($"{Who(m.Seat, RoleId.Mimic)} looked at {names[m.Target]}'s card and became {Text.WithArticle(m.Copied)}.",
                    Set(SlotRef.Player(m.Target)), none, m.Seat);

            case WerewolvesWoke { OtherWolves.Count: 0 } w:
                return new($"{Who(w.Seat, RoleId.Werewolf)} woke as the only Werewolf.", none, none, w.Seat);
            case WerewolvesWoke w when w.Seat < w.OtherWolves.Min():
                return new($"{Text.List(w.OtherWolves.Prepend(w.Seat).Order().Select(s => names[s]))} woke as Werewolves and saw each other.",
                    none, none, w.Seat);

            case HenchmanSawWolves { Wolves.Count: 0 } h:
                return new($"{Who(h.Seat, RoleId.Henchman)} saw that no players woke as Werewolves.", none, none, h.Seat);
            case HenchmanSawWolves h:
                return new($"{Who(h.Seat, RoleId.Henchman)} saw the Werewolves: {Text.List(h.Wolves.Select(s => names[s]))}.", none, none, h.Seat);

            case SiblingsWoke { OtherSiblings.Count: 0 } s:
                return new($"{Who(s.Seat, RoleId.Sibling)} woke alone.", none, none, s.Seat);
            case SiblingsWoke s when s.Seat < s.OtherSiblings.Min():
                return new($"{Text.List(s.OtherSiblings.Prepend(s.Seat).Order().Select(x => names[x]))} woke as Siblings and saw each other.",
                    none, none, s.Seat);

            case CardViewed v:
                return new($"{Who(v.Seat, v.ActingAs)} looked at {Card(v.Slot, v.Seat)}: {Text.Name(v.Seen)}.", Set(v.Slot), none, v.Seat);

            case CardsSwapped c when c.ActingAs == RoleId.Sleepwalker:
                return new($"{Who(c.Seat, c.ActingAs)} sleepwalked and swapped their card with {Card(c.A.Index == c.Seat ? c.B : c.A, c.Seat)}.",
                    none, Set(c.A, c.B), c.Seat);
            case CardsSwapped c when c.A == SlotRef.Player(c.Seat) || c.B == SlotRef.Player(c.Seat):
                return new($"{Who(c.Seat, c.ActingAs)} swapped their card with {Card(c.A.Index == c.Seat && c.A.Kind == SlotKind.Player ? c.B : c.A, c.Seat)}.",
                    none, Set(c.A, c.B), c.Seat);
            case CardsSwapped c:
                return new($"{Who(c.Seat, c.ActingAs)} swapped {Card(c.A, c.Seat)} and {Card(c.B, c.Seat)}.", none, Set(c.A, c.B), c.Seat);

            case PickpocketKept p:
                return new($"{Who(p.Seat, p.ActingAs)} kept their own card.", none, none, p.Seat);

            case ActionSkipped { Forced: true } k:
                return new($"{Who(k.Seat, k.ActingAs)} ran out of time.", none, none, k.Seat);
            case ActionSkipped k:
                return new($"{Who(k.Seat, k.ActingAs)} chose not to act.", none, none, k.Seat);

            default:
                return null;
        }
    }
}
