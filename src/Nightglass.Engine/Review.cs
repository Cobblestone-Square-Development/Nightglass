namespace Nightglass.Engine;

/// <summary>Card positions just after a night event, for the animated replay.</summary>
public sealed record ReviewFrame(GameEvent Event, IReadOnlyList<Card> Players, IReadOnlyList<Card> Center, IReadOnlyList<CardBond> Bonds);

public sealed record ReviewRow(
    int Seat, string Name, RoleId Starting, RoleId Final, VoteChoice Vote, bool Died, bool Won);

/// <summary>Post-game views. All of these read the full event log, so they only work once the game has ended.</summary>
public static class Review
{
    public static IReadOnlyList<ReviewFrame> NightFrames(Game game)
    {
        EnsureEnded(game);
        var players = game.Events.OfType<RoleDealt>().OrderBy(e => e.Seat).Select(e => e.Role).ToList();
        var centerRoles = game.Events.OfType<CenterDealt>().Single().Center;
        var cards = players.Concat(centerRoles).Select((r, id) => new Card(id, r)).ToArray();
        var playerSlots = cards.Take(players.Count).ToArray();
        var centerSlots = cards.Skip(players.Count).ToArray();

        ref Card Cell(SlotRef s) => ref s.Kind == SlotKind.Player ? ref playerSlots[s.Index] : ref centerSlots[s.Index];

        var frames = new List<ReviewFrame>();
        var bonds = new List<CardBond>();
        var inNight = false;
        foreach (var e in game.Events)
        {
            if (e is NightStepStarted) inNight = true;
            if (e is DayStarted) break;
            if (!inNight) continue;

            switch (e)
            {
                case MimicCopied m:
                    playerSlots[m.Seat] = playerSlots[m.Seat] with { Mimicked = m.Copied };
                    break;
                case PlayersBound p:
                    bonds.Add(new CardBond(playerSlots[p.A].Id, playerSlots[p.B].Id));
                    break;
                case WindTurned w:
                    Seating.Apply(playerSlots, Seating.WindMoves(playerSlots.Length, w.Seat, w.Clockwise));
                    break;
                case CardsSwapped s:
                    ref var a = ref Cell(s.A);
                    ref var b = ref Cell(s.B);
                    (a, b) = (b, a);
                    break;
            }
            frames.Add(new ReviewFrame(e, playerSlots.ToArray(), centerSlots.ToArray(), bonds.ToArray()));
        }
        return frames;
    }

    /// <summary>Exactly what this player's phone told them during the night.</summary>
    public static IReadOnlyList<GameEvent> WhatTheyKnew(Game game, int seat)
    {
        EnsureEnded(game);
        return game.Events
            .Where(e => e.Visibility.Kind == VisibilityKind.Private && e.Visibility.Seats.Contains(seat))
            .ToList();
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
