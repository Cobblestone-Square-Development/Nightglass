using Nightglass.Engine;

namespace Nightglass.Engine.Tests;

internal static class TestKit
{
    public static string[] Names(int n) => Enumerable.Range(0, n).Select(i => $"P{i}").ToArray();

    /// <summary>Players get the first roles in order; the last 3 are the center.</summary>
    public static Game Deal(params RoleId[] deal) => Game.CreateDealt(Names(deal.Length - 3), deal);

    public static IReadOnlyList<GameEvent> Ok(this Game game, Command command)
    {
        var result = game.Execute(command);
        if (result is CommandResult.Rejected r) Assert.Fail($"{command} rejected: {r.Reason}");
        return ((CommandResult.Accepted)result).Events;
    }

    public static string Rejects(this Game game, Command command)
    {
        var result = game.Execute(command);
        return Assert.IsType<CommandResult.Rejected>(result).Reason;
    }

    /// <summary>Force through steps until <paramref name="role"/> is the current step.</summary>
    public static void SkipTo(this Game game, RoleId role)
    {
        while (game.Phase == Phase.Night && game.CurrentStepRole != role) game.Ok(new ForceAdvanceNight());
        Assert.Equal(role, game.CurrentStepRole);
    }

    public static void FinishNight(this Game game)
    {
        while (game.Phase == Phase.Night) game.Ok(new ForceAdvanceNight());
    }

    /// <summary>Finish the night, then everyone votes as given (missing seats abstain) and the vote closes.</summary>
    public static Outcome Vote(this Game game, params VoteChoice[] votes)
    {
        game.FinishNight();
        game.Ok(new StartVoting());
        for (var seat = 0; seat < votes.Length; seat++)
            if (votes[seat].Kind != VoteKind.Abstain)
                game.Ok(new SelectVote(seat, votes[seat]));
        game.Ok(new CloseVoting());
        return game.Outcome!;
    }

    public static RoleId RoleAt(this Game game, int seat) => game.CardAt(SlotRef.Player(seat)).Effective;

    public static VoteChoice V(int seat) => VoteChoice.For(seat);
    public static readonly VoteChoice NoOne = VoteChoice.NoOne;
    public static readonly VoteChoice Abstain = VoteChoice.Abstain;

    public static T Single<T>(this IEnumerable<GameEvent> events) where T : GameEvent =>
        Assert.Single(events.OfType<T>());
}
