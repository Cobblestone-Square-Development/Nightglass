namespace Nightglass.Engine;

public enum SlotKind { Player, Center }

/// <summary>A place a card can sit: in front of a player (by seat) or in the center (0..2).</summary>
public readonly record struct SlotRef(SlotKind Kind, int Index)
{
    public static SlotRef Player(int seat) => new(SlotKind.Player, seat);
    public static SlotRef Center(int index) => new(SlotKind.Center, index);
    public override string ToString() => Kind == SlotKind.Player ? $"seat {Index}" : $"center {Index}";
}

/// <summary>A physical card. Its effective role is the copied role once a Mimic card has copied something.</summary>
public sealed record Card(int Id, RoleId Role, RoleId? Mimicked = null)
{
    public RoleId Effective => Mimicked ?? Role;
}

/// <summary>Two cards the Matchmaker bound (by card id): whoever holds one at dawn dies with whoever holds the other.</summary>
public sealed record CardBond(int CardA, int CardB)
{
    public bool Has(int cardId) => CardA == cardId || CardB == cardId;
    public int Other(int cardId) => cardId == CardA ? CardB : CardA;
}

/// <summary>The seating ring: seats in order, clockwise around the table, as the host arranged them in the lobby.</summary>
public static class Seating
{
    /// <summary>
    /// Where each card goes when the Weathervane turns the wind: every player's card but <paramref name="still"/>'s
    /// moves one seat around the ring of the others (skipping <paramref name="still"/>). Pairs are (from, to) seats.
    /// </summary>
    public static IReadOnlyList<(int From, int To)> WindMoves(int players, int still, bool clockwise)
    {
        var ring = Enumerable.Range(0, players).Where(s => s != still).ToArray();
        var step = clockwise ? 1 : ring.Length - 1;
        return ring.Select((from, i) => (from, ring[(i + step) % ring.Length])).ToArray();
    }

    /// <summary>Move cards along <paramref name="moves"/>: each "from" seat's item lands on its "to" seat.</summary>
    public static void Apply<T>(T[] seats, IReadOnlyList<(int From, int To)> moves)
    {
        var before = seats.ToArray();
        foreach (var (from, to) in moves) seats[to] = before[from];
    }
}

public enum VoteKind { Abstain, NoOne, Player }

public readonly record struct VoteChoice(VoteKind Kind, int Seat = -1)
{
    public static readonly VoteChoice Abstain = new(VoteKind.Abstain);
    public static readonly VoteChoice NoOne = new(VoteKind.NoOne);
    public static VoteChoice For(int seat) => new(VoteKind.Player, seat);
}

public enum Phase { Night, Day, Voting, Ended }

/// <summary>Small deterministic RNG (SplitMix64) so a seed reproduces a game on any .NET version.</summary>
public sealed class Rng(ulong seed)
{
    private ulong _state = seed;

    public ulong NextULong()
    {
        var z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Uniform integer in [0, maxExclusive).</summary>
    public int Next(int maxExclusive)
    {
        if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        return (int)(NextULong() % (ulong)maxExclusive);
    }

    public void Shuffle<T>(IList<T> items)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
