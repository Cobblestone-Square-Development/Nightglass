namespace Nightglass.Engine;

public static class VoteResolver
{
    /// <summary>
    /// "No one" is a candidate like any player. Every candidate tied for the most votes is killed;
    /// killing "No one" does nothing. Abstentions count for nobody. Returns the seats that die from the vote.
    /// </summary>
    public static IReadOnlyList<int> Deaths(IReadOnlyList<VoteChoice> votes)
    {
        var tally = new Dictionary<VoteChoice, int>();
        foreach (var v in votes)
            if (v.Kind != VoteKind.Abstain)
                tally[v] = tally.GetValueOrDefault(v) + 1;

        if (tally.Count == 0) return [];
        var max = tally.Values.Max();
        return tally
            .Where(kv => kv.Value == max && kv.Key.Kind == VoteKind.Player)
            .Select(kv => kv.Key.Seat)
            .Order()
            .ToArray();
    }
}

public static class WinResolver
{
    public static Team TeamOf(RoleId effectiveRole) => Roles.Get(effectiveRole).Team;

    /// <param name="finalRoles">Effective role of each player's final card, by seat.</param>
    /// <param name="center">Effective role of each final center card.</param>
    /// <param name="dead">Seats that died (vote + Hunter chain).</param>
    public static Outcome Resolve(IReadOnlyList<RoleId> finalRoles, IReadOnlyList<RoleId> center, IReadOnlyList<int> dead)
    {
        bool DiedAs(RoleId r) => dead.Any(s => finalRoles[s] == r);

        var wolfAmongPlayers = finalRoles.Contains(RoleId.Werewolf);
        var wolfDied = DiedAs(RoleId.Werewolf);

        var villageWins = wolfDied || (!wolfAmongPlayers && dead.Count == 0);

        // Wolves win if a player is a Werewolf and none die; a dead Jester doesn't change that (house rule).
        // With no Werewolf among players, the wolves' helpers (Henchman, Wolf Shaman) win if someone not on the
        // wolf team dies.
        var helpersSoloWin = dead.Any(s => TeamOf(finalRoles[s]) != Team.Wolves);

        // The Apprentice Jester wins with the Jester; with no Jester among the players, it is the Jester.
        var jesters = Enumerable.Range(0, finalRoles.Count).Where(s => finalRoles[s] == RoleId.Jester).ToArray();

        var winners = new List<int>();
        for (var seat = 0; seat < finalRoles.Count; seat++)
        {
            var role = finalRoles[seat];
            var won = TeamOf(role) switch
            {
                Team.Village => villageWins,
                Team.Wolves => wolfAmongPlayers ? !wolfDied : role != RoleId.Werewolf && helpersSoloWin,
                Team.Solo when role == RoleId.ApprenticeJester =>
                    jesters.Length > 0 ? jesters.Any(dead.Contains) : dead.Contains(seat),
                Team.Solo => dead.Contains(seat),
                _ => false,
            };
            if (won) winners.Add(seat);
        }

        var teams = winners.Select(s => TeamOf(finalRoles[s])).Distinct().Order().ToArray();
        return new Outcome(finalRoles.ToArray(), center.ToArray(), dead.Order().ToArray(), winners, teams);
    }
}
