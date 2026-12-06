namespace Nightglass.Engine;

/// <summary>Anything that changes the game. Player commands come from phones; system commands come from the server (timers, host).</summary>
public abstract record Command;

public abstract record PlayerCommand(int Seat) : Command;

/// <summary>Choose one or more players (Mimic, Seer, Pickpocket, Meddler, Night Watch).</summary>
public sealed record ChoosePlayers(int Seat, IReadOnlyList<int> Targets) : PlayerCommand(Seat);

/// <summary>Choose one or more center cards (lone Werewolf, Gravedigger).</summary>
public sealed record ChooseCenter(int Seat, IReadOnlyList<int> Indices) : PlayerCommand(Seat);

public sealed record PickpocketDecide(int Seat, bool Swap) : PlayerCommand(Seat);

/// <summary>The Weathervane turns the wind: every other player's card moves one seat that way.</summary>
public sealed record TurnWind(int Seat, bool Clockwise) : PlayerCommand(Seat);

/// <summary>Confirm an info-only step (wolves, Henchman, Siblings) or trigger the Sleepwalker.</summary>
public sealed record Acknowledge(int Seat) : PlayerCommand(Seat);

/// <summary>Decline an optional action.</summary>
public sealed record Pass(int Seat) : PlayerCommand(Seat);

public sealed record SelectVote(int Seat, VoteChoice Choice) : PlayerCommand(Seat);

public sealed record LockVote(int Seat) : PlayerCommand(Seat);

/// <summary>Move to the next night step. Rejected unless every actor in the current step is done.</summary>
public sealed record AdvanceNight : Command;

/// <summary>Host/timeout: mark unfinished actors as skipped, then advance.</summary>
public sealed record ForceAdvanceNight : Command;

/// <summary>Day timer expired (or host skipped): open the 15s vote.</summary>
public sealed record StartVoting : Command;

/// <summary>Vote timer expired: auto-lock current selections (none = abstain) and resolve.</summary>
public sealed record CloseVoting : Command;

public abstract record CommandResult
{
    public sealed record Accepted(IReadOnlyList<GameEvent> Events) : CommandResult;
    public sealed record Rejected(string Reason) : CommandResult;

    public bool IsAccepted => this is Accepted;
}
