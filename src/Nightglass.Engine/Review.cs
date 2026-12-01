namespace Nightglass.Engine;

/// <summary>Card positions just after a night event, for the animated replay.</summary>
public sealed record ReviewFrame(GameEvent Event, IReadOnlyList<Card> Players, IReadOnlyList<Card> Center, IReadOnlyList<CardBond> Bonds);

public sealed record ReviewRow(
    int Seat, string Name, RoleId Starting, RoleId Final, VoteChoice Vote, bool Died, bool Won);

/// <summary>Post-game views. All of these read the full event log, so they only work once the game has ended.</summary>
public static class Review
{
    /// <summary>The cards on the table after each night event (recorded by the game as it happened).</summary>
    public static IReadOnlyList<ReviewFrame> NightFrames(Game game)
    {
        EnsureEnded(game);
        return game.NightFrames;
    }

    /// <summary>Exactly what this player's phone told them during the night.</summary>
    public static IReadOnlyList<GameEvent> WhatTheyKnew(Game game, int seat)
    {
        EnsureEnded(game);
        return game.PrivateEvents(seat);
    }

    public static IReadOnlyList<ReviewRow> Table(Game game)
    {
        EnsureEnded(game);
        var outcome = game.Outcome!;
        var votes = game.Events.OfType<VotesRevealed>().Single().Votes;
        return Enumerable.Range(0, game.PlayerCount)
            .Select(s => new ReviewRow(
                s, game.Setup.Players[s], game.StartingRole(s), outcome.FinalPlayerRoles[s], votes[s],
                outcome.Dead.Contains(s), outcome.Winners.Contains(s)))
            .ToList();
    }

    private static void EnsureEnded(Game game)
    {
        if (game.Phase != Phase.Ended) throw new InvalidOperationException("The review is only available after the game ends.");
    }
}
