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

    /// <summary>"the Werewolves", "the Seer": everyone who wakes in a role's step.</summary>
    public static string Group(RoleId role) => role switch
    {
        RoleId.Werewolf => "the Werewolves",
        RoleId.Sibling => "the Siblings",
        _ => $"the {Name(role)}",
    };

        public static string TeamName(Team team) => team switch
    {
        Team.Village => "Village",
        Team.Wolves => "Werewolves",
        _ => "Solo",
    };

    /// <summary>"The village wins." / "The werewolves and the Jester win." / "Nobody wins."</summary>
    public static string Winners(Outcome outcome)
    {
        var parts = new List<string>();
        if (outcome.WinningTeams.Contains(Team.Village)) parts.Add("the village");
        if (outcome.WinningTeams.Contains(Team.Wolves)) parts.Add("the werewolves");
        // Solo roles win one by one, so name them.
        parts.AddRange(outcome.Winners.Select(s => outcome.FinalPlayerRoles[s])
            .Where(r => Roles.Get(r).Team == Team.Solo).Distinct().Order().Select(r => $"the {Name(r)}"));
        if (parts.Count == 0) return "Nobody wins this time.";
        var sentence = List(parts);
        var plural = parts.Count > 1 || parts[0] == "the werewolves";
        return char.ToUpper(sentence[0]) + sentence[1..] + (plural ? " win." : " wins.");
    }

    /// <summary>
    /// How a death or a save happened, in the order it happened: "Sam is voted out", "Jo is taken down by the Hunter,
    /// Sam", "Ana is bound to Jo and dies with them", "Ben is saved by the Protector, Kim".
    /// </summary>
    public static string Fate(GameEvent e, IReadOnlyList<string> names) => e switch
    {
        PlayerDied { Cause: DeathCause.Hunter, CausedBy: { } by } d => $"{names[d.Seat]} is taken down by the Hunter, {names[by]}",
        PlayerDied { Cause: DeathCause.Bond, CausedBy: { } by } d => $"{names[d.Seat]} is bound to {names[by]} and dies with them",
        PlayerDied { Cause: DeathCause.Wolves } d => $"{names[d.Seat]} is killed by the Werewolves",
        PlayerDied d => $"{names[d.Seat]} dies",
        PlayerSaved s => $"{names[s.Seat]} is saved by the Protector, {names[s.Protector]}",
        _ => "",
    };

    /// <summary>Deaths and saves together, in the order they happened.</summary>
    /// <summary>A fate for the end of the night's story: a vote death reads "Cleo is voted out".</summary>
    public static string FateLine(GameEvent e, IReadOnlyList<string> names) =>
        e is PlayerDied { Cause: DeathCause.Vote } d ? $"{names[d.Seat]} is voted out" : Fate(e, names);

    public static IReadOnlyList<GameEvent> Fates(IReadOnlyList<PlayerDied> deaths, IReadOnlyList<PlayerSaved> saves) =>
        deaths.Cast<GameEvent>().Concat(saves).OrderBy(e => e.Sequence).ToList();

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

    public static string Direction(bool clockwise) => clockwise ? "clockwise" : "counter-clockwise";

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
            RoleId.Spy => "Remember the Werewolves: they think you're one of them. Tap any center card to carry on (you won't see it).",
            RoleId.Werewolf when prompt.Blind => "There's more than one Werewolf: you see your fellow wolves instead of a center card. Tap any center card to carry on.",
            RoleId.Werewolf => "You're the only Werewolf. You may look at one center card.",
            RoleId.Henchman => "Remember the Werewolves, then tap Got it.",
            RoleId.Sibling => "Remember your Sibling, then tap Got it.",
            RoleId.WolfShaman => "Remember the Werewolves and the Spy, then tap Got it.",
            RoleId.ApprenticeJester => "Remember the Jester, then tap Got it.",
            RoleId.Matchmaker => "Choose two players whose cards to bind, yourself included if you like. If one card's holder dies, so does the other's.",
            RoleId.Seer => "Choose a player to look at.",
            RoleId.Gravedigger => "Choose two center cards to look at.",
            RoleId.Pickpocket => "Choose a player. You'll see their card, then decide whether to take it.",
            RoleId.Meddler => "Choose two other players to swap.",
            RoleId.Weathervane => "Turn the wind: every other player's card moves one seat that way around the table. Yours stays put.",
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
            SpyWoke { Wolves.Count: 0 } => "No Werewolves woke. None are among the players.",
            SpyWoke w => $"The Werewolves: {Names(w.Wolves)}. They think you're one of them.",
            ShamanSaw sh => (sh.Wolves.Count == 0 ? "No players woke as Werewolves." : $"The Werewolves: {Names(sh.Wolves)}.") +
                (sh.Spies.Count == 0 ? " There's no Spy among the players." : $" The Spy: {Names(sh.Spies)}."),
            ApprenticeSawJester { Jesters.Count: 0 } =>
                "Nobody was dealt the Jester. Unless a player ends up with it, you are the Jester: win by dying.",
            ApprenticeSawJester a => $"The Jester: {Names(a.Jesters)}.",
            PlayersBound b when b.A == me || b.B == me =>
                $"You bound your card to {names[b.A == me ? b.B : b.A]}'s. If one card's holder dies, so does the other's.",
            PlayersBound b => $"You bound {names[b.A]}'s and {names[b.B]}'s cards. If one card's holder dies, so does the other's.",
            CardViewed v => $"{Slot(v.Slot, names, me)}: {Name(v.Seen)}.",
            CardsSwapped { A.Kind: SlotKind.Player, B.Kind: SlotKind.Player } c when c.A.Index == me || c.B.Index == me =>
                $"You swapped cards with {N(c.A.Index == me ? c.B.Index : c.A.Index)}.",
            CardsSwapped c => $"You swapped {names[c.A.Index]}'s and {names[c.B.Index]}'s cards.",
            WindTurned w => $"You turned the wind {Direction(w.Clockwise)}. Every other player's card moved one seat.",
            Sleepwalked => "You sleepwalked. Your card swapped with someone's.",
            PickpocketKept => "You kept your own card.",
            ActionSkipped { Forced: true } => "You ran out of time.",
            ActionSkipped => "You chose not to act.",
            _ => null,
        };
    }
}
