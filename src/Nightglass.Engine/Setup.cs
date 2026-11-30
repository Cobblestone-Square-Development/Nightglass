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

public static class Presets
{
    private static readonly RoleId[] Base3 =
        [RoleId.Werewolf, RoleId.Werewolf, RoleId.Seer, RoleId.Pickpocket, RoleId.Meddler, RoleId.Villager];

    private static readonly RoleId[][] Additions =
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
    ];

    public static IReadOnlyList<Preset> Classic { get; } = Build();

    private static List<Preset> Build()
    {
        var list = new List<Preset>();
        var roster = new List<RoleId>(Base3);
        for (var players = SetupRules.MinPlayers; players <= SetupRules.MaxPlayers; players++)
        {
            roster.AddRange(Additions[players - SetupRules.MinPlayers]);
            if (players == 7) roster.Remove(RoleId.Villager);
            list.Add(new Preset($"Classic {players}", players, roster.ToArray()));
        }
        return list;
    }

    public static Preset? ForPlayers(int players) => Classic.FirstOrDefault(p => p.Players == players);
}
