using Nightglass.Engine;

namespace Nightglass.Web.Services;

/// <summary>All player-facing wording in one place.</summary>
public static class Text
{
    public static string Name(RoleId role) => Roles.Get(role).Name;

    public static string WithArticle(RoleId role) => role switch
    {
        RoleId.Sibling => "a Sibling",
        RoleId.Werewolf => "a Werewolf",
        RoleId.Villager => "a Villager",
        _ => $"the {Name(role)}",
    };

    public static string TeamName(Team team) => team switch
    {
        Team.Village => "Village",
        Team.Wolves => "Werewolves",
        _ => "Solo",
    };

    /// <summary>"The village wins." / "The werewolves and the Jester win." / "Nobody wins."</summary>
    public static string Winners(IReadOnlyList<Team> teams)
    {
        if (teams.Count == 0) return "Nobody wins this time.";
        var parts = teams.Select(t => t switch
        {
            Team.Village => "the village",
            Team.Wolves => "the werewolves",
            _ => "the Jester",
        }).ToList();
        var sentence = List(parts);
        var plural = teams.Count > 1 || teams[0] == Team.Wolves;
        return char.ToUpper(sentence[0]) + sentence[1..] + (plural ? " win." : " wins.");
    }

    public static string TeamClass(RoleId role) => TeamClass(Roles.Get(role).Team);

    public static string TeamClass(Team team) => team switch
    {
        Team.Village => "team-village",
        Team.Wolves => "team-wolves",
        _ => "team-solo",
    };

    public static string Ordinal(int n) => (n % 100) switch
    {
        11 or 12 or 13 => $"{n}th",
        _ => (n % 10) switch { 1 => $"{n}st", 2 => $"{n}nd", 3 => $"{n}rd", _ => $"{n}th" },
    };

    public static string Clock(long ms)
    {
        var total = (int)Math.Ceiling(Math.Max(0, ms) / 1000.0);
        return $"{total / 60}:{total % 60:00}";
    }

    public static string List(IEnumerable<string> items)
    {
        var list = items.ToList();
        return list.Count switch
        {
            0 => "",
            1 => list[0],
            _ => string.Join(", ", list.Take(list.Count - 1)) + " and " + list[^1],
        };
    }

    public static string Slot(SlotRef slot, IReadOnlyList<string> names, int? me) =>
        slot.Kind == SlotKind.Center ? $"Center card {slot.Index + 1}"
        : slot.Index == me ? "Your card"
        : $"{names[slot.Index]}'s card";

    public static string StepTitle(RoleId role) => role switch
    {
        RoleId.Werewolf => "The Werewolves wake",
        RoleId.Sibling => "The Siblings wake",
        _ => $"The {Name(role)} wakes",
    };

    /// <summary>What the phone tells the acting player to do.</summary>
    public static string Instruction(Prompt prompt) => prompt.Kind switch
    {
        PromptKind.PickpocketDecide => "Take their card, or keep yours?",
        _ => prompt.ActingAs switch
        {
            RoleId.Mimic => "Choose a player. You'll become their role.",
            RoleId.Werewolf when prompt.Blind => "Remember your fellow wolves. Tap any center card to carry on (you won't see it).",
            RoleId.Werewolf => "You're the only Werewolf. You may look at one center card.",
            RoleId.Henchman => "Remember the Werewolves, then tap Got it.",
            RoleId.Sibling => "Remember your Sibling, then tap Got it.",
            RoleId.Seer => "Choose a player to look at.",
            RoleId.Gravedigger => "Choose two center cards to look at.",
            RoleId.Pickpocket => "Choose a player. You'll see their card, then decide whether to take it.",
            RoleId.Meddler => "Choose two other players to swap.",
            RoleId.Sleepwalker => "Tap to sleepwalk. Your card will swap with someone's.",
            RoleId.NightWatch => "Choose any card to look at, yours included.",
            _ => "",
        },
    };

    /// <summary>One line of "your night", in the second person. Null for events with nothing to say.</summary>
    public static string? Describe(GameEvent e, IReadOnlyList<string> names, int? me)
    {
        string N(int seat) => seat == me ? "you" : names[seat];
        string Names(IEnumerable<int> seats) => List(seats.Select(N));

        return e switch
        {
            RoleDealt d => $"You were dealt {WithArticle(d.Role)}.",
            MimicCopied m => $"You copied {N(m.Target)}. You are now {WithArticle(m.Copied)}.",
            WerewolvesWoke { OtherWolves.Count: 0 } => "You are the only Werewolf.",
            WerewolvesWoke w => $"{(w.OtherWolves.Count == 1 ? "Your fellow wolf" : "Your fellow wolves")}: {Names(w.OtherWolves)}.",
            HenchmanSawWolves { Wolves.Count: 0 } => "No players woke as Werewolves.",
            HenchmanSawWolves h => $"The Werewolves: {Names(h.Wolves)}.",
            SiblingsWoke { OtherSiblings.Count: 0 } => "You woke alone. The other Sibling is in the center.",
            SiblingsWoke s => $"Your Sibling: {Names(s.OtherSiblings)}.",
            CardViewed v => $"{Slot(v.Slot, names, me)}: {Name(v.Seen)}.",
            CardsSwapped { A.Kind: SlotKind.Player, B.Kind: SlotKind.Player } c when c.A.Index == me || c.B.Index == me =>
                $"You swapped cards with {N(c.A.Index == me ? c.B.Index : c.A.Index)}.",
            CardsSwapped c => $"You swapped {names[c.A.Index]}'s and {names[c.B.Index]}'s cards.",
            Sleepwalked => "You sleepwalked. Your card swapped with someone's.",
            PickpocketKept => "You kept your own card.",
            ActionSkipped { Forced: true } => "You ran out of time.",
            ActionSkipped => "You chose not to act.",
            _ => null,
        };
    }
}
