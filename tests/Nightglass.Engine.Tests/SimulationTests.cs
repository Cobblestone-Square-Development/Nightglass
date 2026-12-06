using static Nightglass.Engine.RoleId;
using static Nightglass.Engine.Tests.TestKit;

namespace Nightglass.Engine.Tests;

/// <summary>Thousands of random bot games, checking properties that must hold for every game.</summary>
public class SimulationTests
{
    private static readonly RoleId[] Pool =
    [
        Mimic, Werewolf, Werewolf, Henchman, Sibling, Sibling, Seer, Gravedigger, Pickpocket, Meddler,
        Sleepwalker, NightWatch, Hunter, Jester, Villager, Villager, Villager,
        Spy, WolfShaman, ApprenticeJester, Matchmaker, Protector, Weathervane,
    ];

    /// <summary>A random valid setup: random player count, random subset of the role pool.</summary>
    private static GameSetup RandomSetup(Rng rng)
    {
        var players = SetupRules.MinPlayers + rng.Next(SetupRules.MaxPlayers - SetupRules.MinPlayers + 1);
        var pool = Pool.ToList();
        rng.Shuffle(pool);
        return new GameSetup(Names(players), pool.Take(players + SetupRules.CenterCards).ToArray());
    }

    public static IEnumerable<object[]> Seeds() => Enumerable.Range(0, 20).Select(i => new object[] { (ulong)i * 1000 });

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Random_games_hold_every_invariant(ulong batch)
    {
        for (ulong i = 0; i < 100; i++)
        {
            var seed = batch + i;
            var setupRng = new Rng(seed ^ 0xABCDEF);
            var setup = RandomSetup(setupRng);
            var game = RandomBot.PlayRandomGame(setup, seed, seed * 31 + 7);

            Assert.Equal(Phase.Ended, game.Phase);
            CardsAreConserved(game);
            OutcomeIsConsistent(game);
            ReplayIsDeterministic(game);
            ReviewFramesEndInFinalPositions(game);
        }
    }

    private static void CardsAreConserved(Game game)
    {
        var final = game.Outcome!.FinalPlayerRoles.Concat(game.Outcome.FinalCenterRoles)
            .Select(r => r).ToList();
        // A copied Mimic card shows its copied role; map it back to Mimic for the comparison.
        var mimicCopy = game.Events.OfType<MimicCopied>().SingleOrDefault()?.Copied;
        if (mimicCopy is { } copy) final[final.LastIndexOf(copy)] = Mimic;
        Assert.Equal(game.Setup.Roster.Order(), final.Order());
    }

    private static void OutcomeIsConsistent(Game game)
    {
        var o = game.Outcome!;
        var expected = WinResolver.Resolve(o.FinalPlayerRoles, o.FinalCenterRoles, o.Dead);
        Assert.Equal(expected.Winners, o.Winners);
        Assert.Equal(o.Dead.Order(), game.Events.OfType<PlayerDied>().Select(d => d.Seat).Order());
        // A saved player never dies, and nobody is saved twice.
        var saved = game.Events.OfType<PlayerSaved>().Select(e => e.Seat).ToList();
        Assert.Empty(saved.Intersect(o.Dead));
        Assert.Equal(saved.Count, saved.Distinct().Count());
        Assert.Equal(o.Dead.Count, o.Dead.Distinct().Count());
    }

    private static void ReplayIsDeterministic(Game game)
    {
        var replay = Game.Replay(game.Setup, game.Seed, game.CommandLog);
        Assert.Equal(game.Events.Count, replay.Events.Count);
        Assert.Equal(game.Outcome!.Winners, replay.Outcome!.Winners);
        Assert.Equal(game.Outcome.FinalPlayerRoles, replay.Outcome.FinalPlayerRoles);
    }

    private static void ReviewFramesEndInFinalPositions(Game game)
    {
        var frames = Review.NightFrames(game);
        if (frames.Count == 0) return;
        var last = frames[^1];
        Assert.Equal(game.Outcome!.FinalPlayerRoles, last.Players.Select(c => c.Effective));
        Assert.Equal(game.Outcome.FinalCenterRoles, last.Center.Select(c => c.Effective));
    }

    [Fact]
    public void Same_seed_same_deal()
    {
        var setup = new GameSetup(Names(5), Presets.ForPlayers(5)!.Roster);
        var a = Game.Create(setup, 42);
        var b = Game.Create(setup, 42);
        Assert.Equal(
            Enumerable.Range(0, 5).Select(a.StartingRole),
            Enumerable.Range(0, 5).Select(b.StartingRole));
    }
}
