using System.Text.Json;
using System.Text.Json.Serialization;
using Nightglass.Engine;

namespace Nightglass.Contracts;

/// <summary>Reveal: the cards are dealt and everyone looks at theirs; the night starts once everyone is ready.</summary>
public enum RoomPhase { Lobby, Reveal, Night, Day, Voting, Results }

public sealed record JoinResult(bool Ok, string? Error, string? RoomCode = null, string? PlayerId = null, string? Token = null)
{
    public static JoinResult Fail(string error) => new(false, error);
}

public sealed record PlayerSummary(
    string Id,
    string Name,
    bool IsHost,
    bool IsBot,
    bool Connected,
    int? Seat,
    bool Waiting,
    int Wins,
    int Played);

public sealed record RoomSettings(
    int DaySeconds, bool DaySecondsIsDefault, int VoteSeconds, int NightStepSeconds, GameMode Mode = GameMode.OneNight);

/// <summary>A running timer as an absolute deadline (unix ms), or the time left while paused.</summary>
public sealed record Countdown(long? DeadlineMs, long? PausedRemainingMs);

public sealed record StepInfo(int Index, int Count, RoleId Role, bool Overdue);

/// <summary>Everything for the end-of-game review. Only sent once the game has ended.</summary>
public sealed record ResultInfo(
    Outcome Outcome,
    IReadOnlyList<ReviewRow> Table,
    IReadOnlyList<ReviewFrame> Frames,
    IReadOnlyList<IReadOnlyList<GameEvent>> KnewBySeat,
    IReadOnlyList<PlayerDied> Deaths,
    IReadOnlyList<PlayerSaved> Saves,
    /// <summary>What happened, as headed lists of plain lines: the deal, each night turn (with where moved cards went),
    /// the vote and the end (one-night games). Lines starting with "→" are notes on the line before.</summary>
    IReadOnlyList<StorySection>? Story = null);

/// <summary>One part of What happened: a heading ("The deal", "Turn 2 · Seer", "The vote") and its lines.</summary>
public sealed record StorySection(string Heading, IReadOnlyList<string> Lines);

/// <summary>The choosing Werewolf's confirmed victim (only ever sent to Werewolves).</summary>
public sealed record WolfPick(int Seat, int Target);

/// <summary>
/// A classic game's state: the day, who's alive, the vote's candidates (everyone alive, or the tied in a revote),
/// deaths (roles stay hidden) and each dawn's news. The last three fields are private to one phone: its own answer
/// to the night question, and for a Werewolf the pack and their picks. Table screens get them as null.
/// </summary>
public sealed record ClassicInfo(
    int Day,
    int VoteRound,
    IReadOnlyList<int> Alive,
    IReadOnlyList<int> Candidates,
    IReadOnlyList<ClassicDeath> Deaths,
    IReadOnlyList<ClassicDawn> Dawns,
    int? YourSuspect = null,
    IReadOnlyList<int>? FellowWolves = null,
    IReadOnlyList<WolfPick>? WolfPicks = null,
    string? Question = null,    // your own question tonight (none for a Werewolf)
    int? WolfChooser = null,    // the Werewolf who chooses tonight's victim (sent to Werewolves only)
    ClassicVote? LastVote = null);   // the latest finished vote, for the tally (public)

/// <summary>Everything one phone may know, pushed after every change. Never contains other players' secrets.</summary>
public sealed record PlayerView(
    string RoomCode,
    string YouId,
    bool YouAreHost,
    bool BotsAllowed,
    RoomPhase Phase,
    bool Paused,
    int Round,
    long ServerNowMs,
    IReadOnlyList<PlayerSummary> Players,
    IReadOnlyList<RoleId> Roster,
    bool RosterIsAuto,
    /// <summary>The preset family the roster follows (see <c>Presets.Families</c>), or null for a custom roster.</summary>
    string? PresetId,
    IReadOnlyList<RoleId> NightOrder,
    IReadOnlyList<SetupIssue> SetupIssues,
    RoomSettings Settings,
    Countdown? Countdown,
    IReadOnlyList<string> SeatNames,
    int? YourSeat,
    RoleId? StartingRole,
    StepInfo? Step,
    Prompt? Prompt,
    IReadOnlyList<GameEvent> Knowledge,
    int LockedCount,
    VoteChoice? YourVote,
    bool YourVoteLocked,
    ResultInfo? Result,
    /// <summary>Set while a classic game runs or has just ended (Settings.Mode says which game the lobby will start).</summary>
    ClassicInfo? Classic = null,
    /// <summary>On the card screen (Reveal): how many have seen their card, and whether you have. By day: how many
    /// want to vote now, and whether you do.</summary>
    int ReadyCount = 0,
    bool YouAreReady = false);

/// <summary>What the shared table screen shows: public information only.</summary>
public sealed record TableView(
    string RoomCode,
    RoomPhase Phase,
    bool Paused,
    int Round,
    long ServerNowMs,
    IReadOnlyList<PlayerSummary> Players,
    IReadOnlyList<RoleId> Roster,
    IReadOnlyList<RoleId> NightOrder,
    Countdown? Countdown,
    IReadOnlyList<string> SeatNames,
    StepInfo? Step,
    int LockedCount,
    IReadOnlyList<int> LockedSeats,
    ResultInfo? Result,
    ClassicInfo? Classic = null,
    int ReadyCount = 0);

/// <summary>Messages the server pushes to clients.</summary>
/// <summary>What a TV at /tv shows: a pairing code until a phone pairs with it, then the room its owner hosts.</summary>
public sealed record ScreenView(string? PairCode, string? OwnerId, string? RoomCode);

public interface IGameClient
{
    Task View(PlayerView view);
    Task Table(TableView view);
    Task Screen(ScreenView view);
    Task Kicked(string reason);
    /// <summary>The room is gone (closed by the host, everyone left, or it expired). Phones go home; table screens say so.</summary>
    Task RoomClosed(string reason);
}

public static class HubSettings
{
    public const string Path = "/hub";

    /// <summary>JSON settings shared by server and client so enums travel as readable strings.</summary>
    public static void Configure(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter());
    }
}

/// <summary>Hub method names, so client calls can't drift from the server (a test checks they all exist).</summary>
public static class HubMethods
{
    public const string CreateRoom = nameof(CreateRoom);
    public const string JoinRoom = nameof(JoinRoom);
    public const string Rejoin = nameof(Rejoin);
    public const string WatchTable = nameof(WatchTable);
    public const string WatchScreen = nameof(WatchScreen);
    public const string PairScreen = nameof(PairScreen);
    public const string ShowOnScreens = nameof(ShowOnScreens);
    public const string UnpairScreens = nameof(UnpairScreens);
    public const string Leave = nameof(Leave);
    public const string CloseRoom = nameof(CloseRoom);
    public const string ChoosePlayers = nameof(ChoosePlayers);
    public const string ChooseCenter = nameof(ChooseCenter);
    public const string PickpocketDecide = nameof(PickpocketDecide);
    public const string Acknowledge = nameof(Acknowledge);
    public const string TurnWind = nameof(TurnWind);
    public const string Pass = nameof(Pass);
    public const string SelectVote = nameof(SelectVote);
    public const string LockVote = nameof(LockVote);
    public const string SetRoster = nameof(SetRoster);
    public const string SetPreset = nameof(SetPreset);
    public const string SetMode = nameof(SetMode);
    public const string Suspect = nameof(Suspect);
    public const string SetDaySeconds = nameof(SetDaySeconds);
    public const string MoveSeat = nameof(MoveSeat);
    public const string AddBots = nameof(AddBots);
    public const string TransferHost = nameof(TransferHost);
    public const string HandSeat = nameof(HandSeat);
    public const string Kick = nameof(Kick);
    public const string StartGame = nameof(StartGame);
    public const string ReturnToLobby = nameof(ReturnToLobby);
    public const string Pause = nameof(Pause);
    public const string Unpause = nameof(Unpause);
    public const string ForceStep = nameof(ForceStep);
    /// <summary>I'm ready: I've seen my card (Reveal: the night starts once everyone has), or, by day, I want to vote
    /// now (the vote starts once everyone still in does).</summary>
    public const string Ready = nameof(Ready);
    public const string StartVotingNow = nameof(StartVotingNow);
}
