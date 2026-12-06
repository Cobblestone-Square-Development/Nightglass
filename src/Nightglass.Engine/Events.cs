using System.Text.Json.Serialization;

namespace Nightglass.Engine;

public enum VisibilityKind { Public, Private, Hidden }

/// <summary>
/// Who may see an event while the game is running. Hidden events are seen by nobody until the game ends;
/// after the game ends every event is visible (that is what powers the review screens).
/// </summary>
public sealed record Visibility(VisibilityKind Kind, IReadOnlyList<int> Seats)
{
    public static readonly Visibility Public = new(VisibilityKind.Public, []);
    public static readonly Visibility Hidden = new(VisibilityKind.Hidden, []);
    public static Visibility To(params int[] seats) => new(VisibilityKind.Private, seats);

    public bool IsVisibleTo(int seat) =>
        Kind == VisibilityKind.Public || (Kind == VisibilityKind.Private && Seats.Contains(seat));
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(GameStarted), "gameStarted")]
[JsonDerivedType(typeof(RoleDealt), "roleDealt")]
[JsonDerivedType(typeof(CenterDealt), "centerDealt")]
[JsonDerivedType(typeof(NightStepStarted), "nightStepStarted")]
[JsonDerivedType(typeof(NightStepEnded), "nightStepEnded")]
[JsonDerivedType(typeof(MimicCopied), "mimicCopied")]
[JsonDerivedType(typeof(WerewolvesWoke), "werewolvesWoke")]
[JsonDerivedType(typeof(HenchmanSawWolves), "henchmanSawWolves")]
[JsonDerivedType(typeof(SiblingsWoke), "siblingsWoke")]
[JsonDerivedType(typeof(SpyWoke), "spyWoke")]
[JsonDerivedType(typeof(ShamanSaw), "shamanSaw")]
[JsonDerivedType(typeof(ApprenticeSawJester), "apprenticeSawJester")]
[JsonDerivedType(typeof(PlayersBound), "playersBound")]
[JsonDerivedType(typeof(CardViewed), "cardViewed")]
[JsonDerivedType(typeof(CardsSwapped), "cardsSwapped")]
[JsonDerivedType(typeof(WindTurned), "windTurned")]
[JsonDerivedType(typeof(Sleepwalked), "sleepwalked")]
[JsonDerivedType(typeof(PickpocketKept), "pickpocketKept")]
[JsonDerivedType(typeof(ActionSkipped), "actionSkipped")]
[JsonDerivedType(typeof(DayStarted), "dayStarted")]
[JsonDerivedType(typeof(VotingStarted), "votingStarted")]
[JsonDerivedType(typeof(VoteLocked), "voteLocked")]
[JsonDerivedType(typeof(VotesRevealed), "votesRevealed")]
[JsonDerivedType(typeof(PlayerDied), "playerDied")]
[JsonDerivedType(typeof(PlayerSaved), "playerSaved")]
[JsonDerivedType(typeof(GameEnded), "gameEnded")]
public abstract record GameEvent
{
    public int Sequence { get; init; }
    public Visibility Visibility { get; init; } = Visibility.Public;
}

// ── Setup ────────────────────────────────────────────────────────────────
public sealed record GameStarted(IReadOnlyList<string> Players, IReadOnlyList<RoleId> Roster, ulong Seed) : GameEvent;
public sealed record RoleDealt(int Seat, RoleId Role) : GameEvent;
public sealed record CenterDealt(IReadOnlyList<RoleId> Center) : GameEvent;

// ── Night ────────────────────────────────────────────────────────────────
public sealed record NightStepStarted(int StepIndex, int StepCount, RoleId Role) : GameEvent;
public sealed record NightStepEnded(int StepIndex, RoleId Role) : GameEvent;

/// <summary>The Mimic looked at a card and became that role.</summary>
public sealed record MimicCopied(int Seat, int Target, RoleId Copied) : GameEvent;

/// <summary>A Werewolf woke and saw the other wolves (empty = woke alone).</summary>
public sealed record WerewolvesWoke(int Seat, IReadOnlyList<int> OtherWolves) : GameEvent;

public sealed record HenchmanSawWolves(int Seat, IReadOnlyList<int> Wolves) : GameEvent;

/// <summary>A Sibling woke and saw the other Sibling(s) (empty = woke alone).</summary>
public sealed record SiblingsWoke(int Seat, IReadOnlyList<int> OtherSiblings) : GameEvent;

/// <summary>The Spy woke with the Werewolves and saw them (everyone else who woke in that step; empty = nobody).</summary>
public sealed record SpyWoke(int Seat, IReadOnlyList<int> Wolves) : GameEvent;

/// <summary>The Wolf Shaman saw who woke as Werewolves, and which of the players is the Spy.</summary>
public sealed record ShamanSaw(int Seat, IReadOnlyList<int> Wolves, IReadOnlyList<int> Spies) : GameEvent;

/// <summary>The Apprentice Jester saw who was dealt the Jester (empty = nobody).</summary>
public sealed record ApprenticeSawJester(int Seat, IReadOnlyList<int> Jesters) : GameEvent;

/// <summary>The Matchmaker bound the cards of players A and B (as they were at the time).</summary>
public sealed record PlayersBound(int Seat, RoleId ActingAs, int A, int B) : GameEvent;

/// <summary>Someone looked at a card. <paramref name="ActingAs"/> is the role whose ability they used.</summary>
public sealed record CardViewed(int Seat, RoleId ActingAs, SlotRef Slot, RoleId Seen) : GameEvent;

public sealed record CardsSwapped(int Seat, RoleId ActingAs, SlotRef A, SlotRef B) : GameEvent;

/// <summary>The Weathervane turned the wind: every player's card but theirs moved one seat that way.</summary>
public sealed record WindTurned(int Seat, RoleId ActingAs, bool Clockwise) : GameEvent;

/// <summary>What the Sleepwalker learns: that they moved, not where to.</summary>
public sealed record Sleepwalked(int Seat, RoleId ActingAs) : GameEvent;

public sealed record PickpocketKept(int Seat, RoleId ActingAs, int Target) : GameEvent;

public sealed record ActionSkipped(int Seat, RoleId ActingAs, bool Forced) : GameEvent;

// ── Day & vote ───────────────────────────────────────────────────────────
public sealed record DayStarted : GameEvent;
public sealed record VotingStarted : GameEvent;
public sealed record VoteLocked(int Seat, bool Automatic) : GameEvent;
public sealed record VotesRevealed(IReadOnlyList<VoteChoice> Votes) : GameEvent;

public enum DeathCause { Vote, Hunter, Bond, Wolves }

/// <summary><paramref name="CausedBy"/> is the Hunter who shot them, or the bound partner who died first.</summary>
public sealed record PlayerDied(int Seat, DeathCause Cause, int? CausedBy) : GameEvent;

/// <summary>Someone would have died, but the Protector voted for them.</summary>
public sealed record PlayerSaved(int Seat, int Protector) : GameEvent;

public sealed record GameEnded(Outcome Outcome) : GameEvent;

public sealed record Outcome(
    IReadOnlyList<RoleId> FinalPlayerRoles,
    IReadOnlyList<RoleId> FinalCenterRoles,
    IReadOnlyList<int> Dead,
    IReadOnlyList<int> Winners,
    IReadOnlyList<Team> WinningTeams);
