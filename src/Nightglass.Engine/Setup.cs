namespace Nightglass.Engine;

public sealed record GameSetup(IReadOnlyList<string> Players, IReadOnlyList<RoleId> Roster);

public enum IssueSeverity { Error, Warning }

public sealed record SetupIssue(IssueSeverity Severity, string Message);

public static class SetupRules
{
    public const int CenterCards = 3;
    public const int MinPlayers = 3;
    public const int MaxPlayers = 12;

    public static IReadOnlyList<SetupIssue> Validate(int playerCount, IReadOnlyList<RoleId> roster)
    {
        var issues = new List<SetupIssue>();
        void Error(string m) => issues.Add(new(IssueSeverity.Error, m));
        void Warn(string m) => issues.Add(new(IssueSeverity.Warning, m));

        if (playerCount is < MinPlayers or > MaxPlayers)
            Error($"Games need {MinPlayers}–{MaxPlayers} players.");

        var needed = playerCount + CenterCards;
        if (roster.Count != needed)
            Error($"Pick exactly {needed} roles ({playerCount} players + {CenterCards} center); you have {roster.Count}.");

        var counts = roster.GroupBy(r => r).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (role, count) in counts)
        {
            var def = Roles.Get(role);
            if (count > def.MaxCopies)
                Error($"At most {def.MaxCopies} {def.Name} card(s).");
        }

        int Count(RoleId r) => counts.GetValueOrDefault(r);

        if (Count(RoleId.Werewolf) == 0)
            Warn("No Werewolves in the roster.");
        if (Count(RoleId.Sibling) == 1)
            Warn("Only one Sibling: they can only wake alone (unless the Mimic copies them).");
        if (Count(RoleId.Henchman) > 0 && Count(RoleId.Werewolf) == 0)
            Warn("A Henchman without Werewolves has nobody to serve.");
        if (Count(RoleId.WolfShaman) > 0 && Count(RoleId.Werewolf) == 0)
            Warn("A Wolf Shaman without Werewolves has nobody to serve.");
        if (Count(RoleId.Spy) > 0 && Count(RoleId.Werewolf) == 0)
            Warn("A Spy without Werewolves has nobody to fool, and never wakes.");
        if (Count(RoleId.WolfShaman) > 0 && Count(RoleId.Spy) == 0)
            Warn("Without a Spy, the Wolf Shaman only sees the Werewolves.");
        if (Count(RoleId.ApprenticeJester) > 0 && Count(RoleId.Jester) == 0)
            Warn("Without a Jester, the Apprentice Jester plays as the Jester.");
        var wolfTeam = Count(RoleId.Werewolf) + Count(RoleId.Henchman) + Count(RoleId.WolfShaman);
        if (playerCount >= MinPlayers && wolfTeam * 2 > playerCount + 1)
            Warn("More than half the players could be on the wolf team.");

        return issues;
    }

    public static bool IsValid(int playerCount, IReadOnlyList<RoleId> roster) =>
        Validate(playerCount, roster).All(i => i.Severity != IssueSeverity.Error);
}

public sealed record Preset(string Name, int Players, IReadOnlyList<RoleId> Roster);

/// <summary>A named set of presets, one per supported player count (e.g. "Moonrise 7").</summary>
public sealed record PresetFamily(string Id, string Name, string Description, IReadOnlyList<Preset> ByPlayers)
{
    public Preset? For(int players) => ByPlayers.FirstOrDefault(p => p.Players == players);
}

public static class Presets
{
    public const string DefaultId = "classic";

    /// <summary>The standard game.</summary>
    public static PresetFamily ClassicFamily { get; } = Build(DefaultId, "Classic",
        "The standard game. A good first night.",
        [RoleId.Werewolf, RoleId.Werewolf, RoleId.Seer, RoleId.Pickpocket, RoleId.Meddler, RoleId.Villager],
        [
            [],                                   // 3 players
            [RoleId.NightWatch],                  // 4
            [RoleId.Henchman],                    // 5
            [RoleId.Jester],                      // 6
            [RoleId.Sibling, RoleId.Sibling],     // 7 (drops a Villager below)
            [RoleId.Hunter],                      // 8
            [RoleId.Mimic],                       // 9
            [RoleId.Sleepwalker],                 // 10
            [RoleId.Gravedigger],                 // 11
            [RoleId.Villager],                    // 12
        ],
        dropVillagerAt: 7);

    /// <summary>A step up: no plain Villagers, and the gentler wave 2 roles.</summary>
    public static PresetFamily Moonrise { get; } = Build("moonrise", "Moonrise",
        "Every card does something. The Spy, Protector and Matchmaker join in.",
        [RoleId.Werewolf, RoleId.Werewolf, RoleId.Seer, RoleId.Pickpocket, RoleId.Meddler, RoleId.Sleepwalker],
        [
            [],                     // 3 players
            [RoleId.NightWatch],    // 4
            [RoleId.Henchman],      // 5
            [RoleId.Jester],        // 6
            [RoleId.Spy],           // 7
            [RoleId.Hunter],        // 8
            [RoleId.Protector],     // 9
            [RoleId.Mimic],         // 10
            [RoleId.Matchmaker],    // 11
            [RoleId.Gravedigger],   // 12
        ]);

    /// <summary>The busiest: a Spy every game, both Jesters, every wave 2 role early and cards on the move.</summary>
    public static PresetFamily WitchingHour { get; } = Build("witching-hour", "Witching Hour",
        "Chaos. A Spy in every game, two Jesters, bonds and cards on the move, and little to go on.",
        [RoleId.Werewolf, RoleId.Werewolf, RoleId.Spy, RoleId.Pickpocket, RoleId.Meddler, RoleId.Sleepwalker],
        [
            [],                           // 3 players
            [RoleId.Jester],              // 4
            [RoleId.ApprenticeJester],    // 5
            [RoleId.WolfShaman],          // 6
            [RoleId.Matchmaker],          // 7
            [RoleId.Hunter],              // 8
            [RoleId.Mimic],               // 9
            [RoleId.Protector],           // 10
            [RoleId.Seer],                // 11
            [RoleId.NightWatch],          // 12
        ]);

    /// <summary>In the order the lobby offers them, gentlest first.</summary>
    public static IReadOnlyList<PresetFamily> Families { get; } = [ClassicFamily, Moonrise, WitchingHour];

    public static PresetFamily? Family(string id) => Families.FirstOrDefault(f => f.Id == id);

    public static IReadOnlyList<Preset> Classic => ClassicFamily.ByPlayers;

    /// <summary>The Classic preset for a player count.</summary>
    public static Preset? ForPlayers(int players) => ClassicFamily.For(players);

    /// <summary>Start from <paramref name="base3"/> (3 players) and add one entry of <paramref name="additions"/> per player.</summary>
    private static PresetFamily Build(string id, string name, string description, RoleId[] base3, RoleId[][] additions,
        int? dropVillagerAt = null)
    {
        var list = new List<Preset>();
        var roster = new List<RoleId>(base3);
        for (var players = SetupRules.MinPlayers; players <= SetupRules.MaxPlayers; players++)
        {
            roster.AddRange(additions[players - SetupRules.MinPlayers]);
            if (players == dropVillagerAt) roster.Remove(RoleId.Villager);
            list.Add(new Preset($"{name} {players}", players, roster.ToArray()));
        }
        return new PresetFamily(id, name, description, list);
    }
}
