using System.Security.Cryptography;
using Nightglass.Contracts;
using System.Runtime.CompilerServices;
using Nightglass.Engine;

[assembly: InternalsVisibleTo("Nightglass.Server.Tests")]
[assembly: InternalsVisibleTo("Nightglass.Web.Tests")]

namespace Nightglass.Server.Rooms;

/// <summary>
/// One room: its members, settings, current game and timers. Every public method takes the room lock, so the
/// hub and the ticker can call in from any thread. Methods return null on success or an error message.
/// </summary>
public sealed class Room
{
    private sealed class Member(string id, string token, string name, bool isBot)
    {
        public string Id { get; } = id;
        public string Token { get; } = token;
        public string Name { get; set; } = name;
        public bool IsBot { get; } = isBot;
        public HashSet<string> Connections { get; } = [];
        public bool Waiting { get; set; }
        public int Wins { get; set; }
        public int Played { get; set; }
        public DateTimeOffset? DisconnectedSince { get; set; }
        public bool Connected => IsBot || Connections.Count > 0;
    }

    private readonly Lock _gate = new();
    private readonly TimeProvider _time;
    private readonly RoomOptions _options;
    private readonly Rng _botRng = new((ulong)RandomNumberGenerator.GetInt32(int.MaxValue));
    private readonly List<Member> _members = []; // ring order
    private readonly HashSet<string> _tables = [];

    private string? _hostId;
    private List<RoleId>? _customRoster;
    /// <summary>The preset family used while there's no custom roster; it follows the player count.</summary>
    private string _presetId = Presets.DefaultId;
    private int? _daySecondsOverride;

    private Game? _game;
    /// <summary>Classic Werewolf (many nights and days). At most one of _game and _classic is set.</summary>
    private ClassicGame? _classic;
    private GameMode _mode = GameMode.OneNight;
    private string?[] _seatPlayers = [];
    private int _round;
    private bool _scored;

    // Timers. All absolute; while paused they're converted to "remaining" and restored on resume.
    private string _timedKey = "";
    private DateTimeOffset _phaseStartedAt;
    private DateTimeOffset? _deadline;     // day / vote
    private DateTimeOffset? _stepMinAt;    // night: earliest auto-advance
    private DateTimeOffset? _stepOverdueAt;
    private bool _overdueAnnounced;
    private bool _paused;
    private TimeSpan? _pausedDeadline, _pausedStepMin, _pausedOverdue, _pausedPhaseStart;

    /// <summary>Tests swap this to deal known cards.</summary>
    internal Func<GameSetup, ulong, Game> GameFactory { get; set; } = Game.Create;

    /// <summary>Tests swap this to deal known cards in classic games.</summary>
    internal Func<IReadOnlyList<string>, ulong, ClassicGame> ClassicFactory { get; set; } = ClassicGame.Create;

    private Phase? PhaseNow => _game?.Phase ?? _classic?.Phase;

    /// <summary>The cards are dealt and everyone is looking at theirs: the night waits until every seat is ready.</summary>
    private bool _revealing;
    private readonly HashSet<int> _ready = [];
    /// <summary>By day: the seats that pressed Vote now. The vote starts once everyone still in has.</summary>
    private readonly HashSet<int> _voteReady = [];
    private bool Revealing => _revealing && PhaseNow == Phase.Night;
    private bool StepComplete => _game?.IsStepComplete ?? _classic?.IsStepComplete ?? false;

    public string Code { get; }
    public DateTimeOffset LastActivity { get; private set; }

    public Room(string code, TimeProvider time, RoomOptions options)
    {
        Code = code;
        _time = time;
        _options = options;
        LastActivity = Now;
    }

    private DateTimeOffset Now => _time.GetUtcNow();

    // ── Membership ───────────────────────────────────────────────────────

    public JoinResult Join(string name, string connectionId)
    {
        if (Closed) return JoinResult.Fail("That room has closed.");
        lock (_gate)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return JoinResult.Fail("Enter a name.");
            if (name.Length > _options.MaxNameLength) return JoinResult.Fail($"Names are at most {_options.MaxNameLength} characters.");
            if (_members.Any(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)))
                return JoinResult.Fail("Someone here already has that name.");
            if (_members.Count >= _options.MaxMembers) return JoinResult.Fail("This room is full.");

            var member = new Member(NewId(), NewToken(), name, isBot: false) { Waiting = GameInProgress };
            member.Connections.Add(connectionId);
            _members.Add(member);
            _hostId ??= member.Id;
            Touch();
            return new JoinResult(true, null, Code, member.Id, member.Token);
        }
    }

    public JoinResult Resume(string token, string connectionId)
    {
        if (Closed) return JoinResult.Fail("That room has closed.");
        lock (_gate)
        {
            var member = _members.FirstOrDefault(m => !m.IsBot && CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(m.Token), System.Text.Encoding.UTF8.GetBytes(token ?? "")));
            if (member is null) return JoinResult.Fail("That seat is gone. Join again with your name.");
            member.Connections.Add(connectionId);
            member.DisconnectedSince = null;
            Touch();
            return new JoinResult(true, null, Code, member.Id, member.Token);
        }
    }

    public void WatchTable(string connectionId)
    {
        lock (_gate)
        {
            _tables.Add(connectionId);
            Touch();
        }
    }

    public void Disconnect(string connectionId)
    {
        lock (_gate)
        {
            _tables.Remove(connectionId);
            foreach (var m in _members)
                if (m.Connections.Remove(connectionId) && m.Connections.Count == 0)
                    m.DisconnectedSince = Now;
        }
    }

    /// <summary>A player leaves for good. Not allowed while they hold a seat in a running game.</summary>
    public string? Leave(string playerId)
    {
        lock (_gate)
        {
            if (Find(playerId) is not { } member) return null;
            if (GameInProgress && _seatPlayers.Contains(playerId)) return "You can't leave in the middle of a game.";
            _members.Remove(member);
            if (_hostId == playerId) _hostId = _members.FirstOrDefault(m => !m.IsBot && m.Connected)?.Id ?? _members.FirstOrDefault(m => !m.IsBot)?.Id;
            return Touched();
        }
    }

    public bool IsHost(string playerId)
    {
        lock (_gate) return _hostId == playerId;
    }

    public bool HasMember(string playerId)
    {
        lock (_gate) return !Closed && _members.Any(m => m.Id == playerId);
    }

    /// <summary>No real players left (only bots, or nobody).</summary>
    public bool IsEmpty
    {
        get { lock (_gate) return _members.All(m => m.IsBot); }
    }

    // ── Closing ──────────────────────────────────────────────────────────

    public bool Closed { get; private set; }

    /// <summary>Everyone who must be told a room has closed: players' phones and table screens.</summary>
    public sealed record Closure(IReadOnlyList<string> Phones, IReadOnlyList<string> Tables);

    /// <summary>The host ends the room for everyone, in any phase.</summary>
    public (string? Error, Closure? Closure) Close(string hostId)
    {
        lock (_gate)
        {
            if (HostCheck(hostId) is { } error) return (error, null);
            return (null, Shutdown());
        }
    }

    /// <summary>Close the room now (last player left, or it expired). Safe to call twice.</summary>
    public Closure Shutdown()
    {
        lock (_gate)
        {
            var closure = new Closure(_members.SelectMany(m => m.Connections).Distinct().ToList(), _tables.ToList());
            Closed = true;
            _game = null;
            foreach (var m in _members) m.Connections.Clear();
            _tables.Clear();
            return closure;
        }
    }

    /// <summary>
    /// Expired: no real player has been connected for <paramref name="idle"/>. A TV left on doesn't keep a room alive,
    /// and a room full of connected phones never expires, however long the break.
    /// </summary>
    public bool IsAbandoned(TimeSpan idle)
    {
        lock (_gate)
        {
            var humans = _members.Where(m => !m.IsBot).ToList();
            if (humans.Count == 0) return true;
            if (humans.Any(m => m.Connections.Count > 0)) return false;
            var lastSeen = humans.Select(m => m.DisconnectedSince ?? LastActivity).Append(LastActivity).Max();
            return Now - lastSeen > idle;
        }
    }

    // ── Host: lobby setup ────────────────────────────────────────────────

    public string? SetRoster(string hostId, IReadOnlyList<RoleId>? roster)
    {
        lock (_gate)
        {
            if ((HostCheck(hostId) ?? BetweenGames()) is { } error) return error;
            _customRoster = roster?.ToList();
            return Touched();
        }
    }

    /// <summary>Use a preset family (Classic, Moonrise, …): the roster then follows the player count.</summary>
    public string? SetPreset(string hostId, string presetId)
    {
        lock (_gate)
        {
            if ((HostCheck(hostId) ?? BetweenGames()) is { } error) return error;
            if (Presets.Family(presetId) is null) return "Unknown preset.";
            _presetId = presetId;
            _customRoster = null;
            return Touched();
        }
    }

    /// <summary>Choose the game: Nightglass's one night, or classic Werewolf.</summary>
    public string? SetMode(string hostId, GameMode mode)
    {
        lock (_gate)
        {
            if ((HostCheck(hostId) ?? BetweenGames()) is { } error) return error;
            if (!Enum.IsDefined(mode)) return "Unknown game.";
            _mode = mode;
            return Touched();
        }
    }

    public string? SetDaySeconds(string hostId, int? seconds)
    {
        lock (_gate)
        {
            if ((HostCheck(hostId) ?? BetweenGames()) is { } error) return error;
            if (seconds is { } s && (s < _options.MinDaySeconds || s > _options.MaxDaySeconds))
                return $"Day length must be {_options.MinDaySeconds / 60}–{_options.MaxDaySeconds / 60} minutes.";
            _daySecondsOverride = seconds;
            return Touched();
        }
    }

    public string? MoveSeat(string hostId, string playerId, int index)
    {
        lock (_gate)
        {
            if ((HostCheck(hostId) ?? BetweenGames()) is { } error) return error;
            var member = Find(playerId);
            if (member is null) return "Unknown player.";
            if (index < 0 || index >= _members.Count) return "Invalid position.";
            _members.Remove(member);
            _members.Insert(index, member);
            return Touched();
        }
    }

    public string? AddBots(string hostId, int count)
    {
        lock (_gate)
        {
            if (!_options.AllowBots) return "Bots are only available in development.";
            if ((HostCheck(hostId) ?? BetweenGames()) is { } error) return error;
            for (var i = 0; i < count && _members.Count < _options.MaxMembers; i++)
            {
                var n = 1;
                while (_members.Any(m => m.Name == $"Bot {n}")) n++;
                _members.Add(new Member(NewId(), NewToken(), $"Bot {n}", isBot: true));
            }
            return Touched();
        }
    }

    public string? TransferHost(string hostId, string playerId)
    {
        lock (_gate)
        {
            if (HostCheck(hostId) is { } error) return error;
            if (Find(playerId) is not { IsBot: false } target) return "Pick a human player.";
            _hostId = target.Id;
            return Touched();
        }
    }

    /// <summary>Remove a player. Mid-game their seat stays (empty) so the host can hand it to someone waiting.</summary>
    public (string? Error, IReadOnlyList<string> KickedConnections) Kick(string hostId, string playerId)
    {
        lock (_gate)
        {
            if (HostCheck(hostId) is { } error) return (error, []);
            if (playerId == hostId) return ("You can't kick yourself.", []);
            var member = Find(playerId);
            if (member is null) return ("Unknown player.", []);
            _members.Remove(member);
            Touch();
            return (null, member.Connections.ToList());
        }
    }

    /// <summary>Give a seat in the running game to a waiting player (replacing someone who left).</summary>
    public string? HandSeat(string hostId, int seat, string toPlayerId)
    {
        lock (_gate)
        {
            if (HostCheck(hostId) is { } error) return error;
            if (!GameInProgress) return "No game is running.";
            if (seat < 0 || seat >= _seatPlayers.Length) return "Unknown seat.";
            if (Find(toPlayerId) is not { Waiting: true } to) return "Pick a player who is waiting.";
            if (Find(_seatPlayers[seat]) is { } from) from.Waiting = true;
            to.Waiting = false;
            _seatPlayers[seat] = to.Id;
            return Touched();
        }
    }

    // ── Host: game control ───────────────────────────────────────────────

    public string? StartGame(string hostId)
    {
        lock (_gate)
        {
            if ((HostCheck(hostId) ?? BetweenGames()) is { } error) return error;
            var players = _members.ToList();
            var roster = CurrentRoster(players.Count);
            var errors = SetupIssuesFor(players.Count).Where(i => i.Severity == IssueSeverity.Error).ToList();
            if (errors.Count > 0) return errors[0].Message;

            var seed = (ulong)RandomNumberGenerator.GetInt32(int.MaxValue) << 31 ^ (ulong)RandomNumberGenerator.GetInt32(int.MaxValue);
            var names = players.Select(p => p.Name).ToArray();
            if (_mode == GameMode.Classic)
            {
                _classic = ClassicFactory(names, seed);
                _game = null;
            }
            else
            {
                _game = GameFactory(new GameSetup(names, roster), seed);
                _classic = null;
            }
            _seatPlayers = players.Select(p => (string?)p.Id).ToArray();
            _revealing = _options.WaitForReady;
            _ready.Clear();
            _round++;
            _scored = false;
            _paused = false;
            _timedKey = "";
            SyncTimers();
            return Touched();
        }
    }

    /// <summary>Abandon the current game (or leave the results) and go back to the lobby.</summary>
    public string? ReturnToLobby(string hostId)
    {
        lock (_gate)
        {
            if (HostCheck(hostId) is { } error) return error;
            _game = null;
            _classic = null;
            _revealing = false;
            _seatPlayers = [];
            _paused = false;
            _deadline = _stepMinAt = _stepOverdueAt = null;
            foreach (var m in _members) m.Waiting = false;
            return Touched();
        }
    }

    public string? Pause(string hostId)
    {
        lock (_gate)
        {
            if (HostCheck(hostId) is { } error) return error;
            if (!GameInProgress) return "Nothing to pause.";
            if (_paused) return null;
            var now = Now;
            _pausedDeadline = _deadline - now;
            _pausedStepMin = _stepMinAt - now;
            _pausedOverdue = _stepOverdueAt - now;
            _pausedPhaseStart = now - _phaseStartedAt;
            _paused = true;
            return Touched();
        }
    }

    public string? Resume(string hostId)
    {
        lock (_gate)
        {
            if (HostCheck(hostId) is { } error) return error;
            if (!_paused) return null;
            var now = Now;
            _deadline = now + _pausedDeadline;
            _stepMinAt = now + _pausedStepMin;
            _stepOverdueAt = now + _pausedOverdue;
            _phaseStartedAt = now - (_pausedPhaseStart ?? TimeSpan.Zero);
            _paused = false;
            return Touched();
        }
    }

    /// <summary>Host skips a stalled night step. Not allowed before the minimum step time (that would leak timing).</summary>
    public string? ForceStep(string hostId)
    {
        lock (_gate)
        {
            if (HostCheck(hostId) is { } error) return error;
            if (Revealing) return BeginNight();   // the host starts without the stragglers
            if (PhaseNow != Phase.Night) return "It is not night.";
            if (_paused) return "The game is paused.";
            if (Now < _stepMinAt) return "Wait for the step's minimum time.";
            return Run(new ForceAdvanceNight());
        }
    }

    public string? StartVotingNow(string hostId)
    {
        lock (_gate)
        {
            if (HostCheck(hostId) is { } error) return error;
            if (PhaseNow != Phase.Day) return "It is not day.";
            return Run(new StartVoting());
        }
    }

    // ── Player actions ───────────────────────────────────────────────────

    /// <summary>
    /// A player is ready: on the card screen, they've seen their card (the night begins when every seat is ready); by
    /// day, they want to vote now (the vote begins when everyone still in does).
    /// </summary>
    public string? Ready(string playerId)
    {
        lock (_gate)
        {
            var seat = Array.IndexOf(_seatPlayers, playerId);
            if (Revealing)
            {
                if (seat < 0) return "You're not in this game.";
                _ready.Add(seat);
                return AllReady ? BeginNight() : Touched();
            }
            if (PhaseNow == Phase.Day && !_paused)
            {
                if (seat < 0) return "You're not in this game.";
                if (_classic is { } c && !c.IsAlive(seat)) return "You're out of the game.";
                _voteReady.Add(seat);
                return AllVoteReady ? Run(new StartVoting()) : Touched();
            }
            return null;   // nothing to wait for
        }
    }

    /// <summary>Everyone still in wants to vote (seats left empty count as ready).</summary>
    private bool AllVoteReady => Enumerable.Range(0, _seatPlayers.Length)
        .Where(s => _classic?.IsAlive(s) ?? true)
        .All(s => _voteReady.Contains(s) || Find(_seatPlayers[s]) is null);

    /// <summary>Every seat is ready (seats left empty count as ready).</summary>
    private bool AllReady => Enumerable.Range(0, _seatPlayers.Length).All(s => _ready.Contains(s) || Find(_seatPlayers[s]) is null);

    private string? BeginNight()
    {
        _revealing = false;
        _timedKey = "";
        SyncTimers();
        return Touched();
    }

    /// <summary>Run a player's night or vote command for whatever seat they hold.</summary>
    public string? Act(string playerId, Func<int, PlayerCommand> make)
    {
        lock (_gate)
        {
            if (_game is null && _classic is null) return "No game is running.";
            if (Revealing) return "Everyone is still looking at their cards.";
            if (_paused) return "The game is paused.";
            var seat = Array.IndexOf(_seatPlayers, playerId);
            if (seat < 0) return "You're not in this game.";
            return Run(make(seat));
        }
    }

    // ── Ticking ──────────────────────────────────────────────────────────

    /// <summary>Advance timers and bots. Returns true if anything visible changed.</summary>
    public bool Tick()
    {
        lock (_gate)
        {
            var changed = false;
            var now = Now;

            // Hand host to someone present if the host has been gone too long.
            if (Find(_hostId) is { Connected: false, DisconnectedSince: { } since } &&
                now - since > TimeSpan.FromSeconds(_options.HostGraceSeconds) &&
                _members.FirstOrDefault(m => !m.IsBot && m.Connected) is { } next)
            {
                _hostId = next.Id;
                changed = true;
            }

            if (PhaseNow is null or Phase.Ended || _paused) return changed;

            if (Revealing)
            {
                // Bots glance at their cards and are ready.
                if (now - _phaseStartedAt >= _options.BotDelay)
                    for (var seat = 0; seat < _seatPlayers.Length; seat++)
                        if (Find(_seatPlayers[seat]) is { IsBot: true } && _ready.Add(seat)) changed = true;
                if (AllReady) { BeginNight(); changed = true; }
                return changed;
            }

            changed |= _classic is not null ? TickClassicBots(now) : TickBots(now);

            switch (PhaseNow)
            {
                case Phase.Night when StepComplete && now >= _stepMinAt:
                    Run(new AdvanceNight());
                    changed = true;
                    break;
                case Phase.Night when !_overdueAnnounced && now >= _stepOverdueAt:
                    _overdueAnnounced = true;
                    changed = true;
                    break;
                case Phase.Day when now >= _deadline:
                    Run(new StartVoting());
                    changed = true;
                    break;
                case Phase.Day when now - _phaseStartedAt >= _options.BotDelay:
                    // Bots are ready to vote as soon as the humans are.
                    for (var seat = 0; seat < _seatPlayers.Length; seat++)
                        if (Find(_seatPlayers[seat]) is { IsBot: true } && (_classic?.IsAlive(seat) ?? true) && _voteReady.Add(seat))
                            changed = true;
                    if (changed && AllVoteReady) Run(new StartVoting());
                    break;
                case Phase.Voting when now >= _deadline:
                    Run(new CloseVoting());
                    changed = true;
                    break;
            }
            return changed;
        }
    }

    private bool TickBots(DateTimeOffset now)
    {
        if (now - _phaseStartedAt < _options.BotDelay) return false;
        var changed = false;
        for (var seat = 0; seat < _seatPlayers.Length; seat++)
        {
            if (Find(_seatPlayers[seat]) is not { IsBot: true }) continue;
            if (_game!.Phase == Phase.Night && RandomBot.NightAction(_game, seat, _botRng) is { } action)
                changed |= _game.Execute(action).IsAccepted;
            else if (_game.Phase == Phase.Voting && !_game.IsLocked(seat))
            {
                _game.Execute(new SelectVote(seat, RandomBot.Vote(_game, seat, _botRng)));
                changed |= _game.Execute(new LockVote(seat)).IsAccepted;
            }
            if (_game.Phase == Phase.Ended) break;
        }
        if (changed) AfterGameChange();
        return changed;
    }

    private bool TickClassicBots(DateTimeOffset now)
    {
        if (now - _phaseStartedAt < _options.BotDelay) return false;
        var game = _classic!;
        var changed = false;
        for (var seat = 0; seat < _seatPlayers.Length && game.Phase != Phase.Ended; seat++)
        {
            if (Find(_seatPlayers[seat]) is not { IsBot: true } || !game.IsAlive(seat)) continue;
            if (game.Phase == Phase.Night)
                foreach (var c in ClassicBot.Night(game, seat, _botRng).ToList()) changed |= game.Execute(c).IsAccepted;
            else if (game.Phase == Phase.Voting && !game.IsLocked(seat))
            {
                game.Execute(new SelectVote(seat, ClassicBot.Vote(game, seat, _botRng)));
                changed |= game.Execute(new LockVote(seat)).IsAccepted;
            }
        }
        if (changed) AfterGameChange();
        return changed;
    }

    // ── Views ────────────────────────────────────────────────────────────

    public sealed record Snapshot(
        IReadOnlyList<(string Connection, PlayerView View)> Players,
        IReadOnlyList<(string Connection, TableView View)> Tables);

    /// <summary>Build every connected client's view under the lock, to be sent outside it.</summary>
    public Snapshot TakeSnapshot()
    {
        lock (_gate)
        {
            var players = new List<(string, PlayerView)>();
            foreach (var m in _members)
            {
                if (m.Connections.Count == 0) continue;
                var view = BuildPlayerView(m);
                players.AddRange(m.Connections.Select(c => (c, view)));
            }
            var table = _tables.Count > 0 ? BuildTableView() : null;
            return new Snapshot(players, _tables.Select(c => (c, table!)).ToList());
        }
    }

    public PlayerView ViewFor(string playerId)
    {
        lock (_gate) return BuildPlayerView(Find(playerId) ?? throw new KeyNotFoundException(playerId));
    }

    public TableView TableViewNow()
    {
        lock (_gate) return BuildTableView();
    }

    private PlayerView BuildPlayerView(Member me)
    {
        if (_classic is not null) return BuildClassicPlayerView(me, _classic);
        var game = _game;
        var seat = Array.IndexOf(_seatPlayers, me.Id) is var s and >= 0 ? s : (int?)null;
        var inGame = game is not null && seat is not null;
        var roster = game?.Setup.Roster ?? CurrentRoster(_members.Count);

        return new PlayerView(
            RoomCode: Code,
            YouId: me.Id,
            YouAreHost: me.Id == _hostId,
            BotsAllowed: _options.AllowBots,
            Phase: RoomPhaseNow,
            Paused: _paused,
            Round: _round,
            ServerNowMs: Now.ToUnixTimeMilliseconds(),
            Players: Summaries(),
            Roster: roster,
            RosterIsAuto: _customRoster is null,
            PresetId: _customRoster is null ? _presetId : null,
            NightOrder: game?.NightPlan ?? NightOrderOf(roster),
            SetupIssues: game is null || game.Phase == Phase.Ended ? SetupIssuesFor(_members.Count) : [],
            Settings: Settings(),
            Countdown: CountdownNow(),
            SeatNames: game?.Setup.Players ?? [],
            YourSeat: seat,
            StartingRole: inGame ? game!.StartingRole(seat!.Value) : null,
            Step: StepNow(),
            Prompt: inGame && !_paused && !Revealing ? game!.GetPrompt(seat!.Value) : null,
            Knowledge: inGame
                ? game!.Events.Where(e => e.Visibility.Kind == VisibilityKind.Private && e.Visibility.Seats.Contains(seat!.Value)).ToList()
                : [],
            LockedCount: game is { Phase: Phase.Voting or Phase.Ended } ? game.LockedCount : 0,
            YourVote: inGame && game!.Phase is Phase.Voting or Phase.Ended ? game.SelectedVote(seat!.Value) : null,
            YourVoteLocked: inGame && game!.IsLocked(seat!.Value),
            Result: ResultNow(),
            ReadyCount: ReadyCount,
            YouAreReady: seat is { } r && IsReady(r));
    }

    private PlayerView BuildClassicPlayerView(Member me, ClassicGame game)
    {
        var seat = Array.IndexOf(_seatPlayers, me.Id) is var s and >= 0 ? s : (int?)null;
        var wolf = seat is { } w && game.IsWolf(w);
        var classic = ClassicNow(game) with
        {
            YourSuspect = seat is { } a ? game.SuspectOf(a) : null,
            Question = seat is { } q ? game.QuestionFor(q) : null,
            FellowWolves = wolf && game.Phase != Phase.Ended
                ? Enumerable.Range(0, game.PlayerCount).Where(o => o != seat && game.IsWolf(o)).ToList()
                : null,
            WolfPicks = wolf && game.Phase == Phase.Night
                ? game.WolfPicks.Select(p => new WolfPick(p.Key, p.Value)).OrderBy(p => p.Seat).ToList()
                : null,
            WolfChooser = wolf ? game.Chooser : null,
        };
        return new PlayerView(
            RoomCode: Code,
            YouId: me.Id,
            YouAreHost: me.Id == _hostId,
            BotsAllowed: _options.AllowBots,
            Phase: RoomPhaseNow,
            Paused: _paused,
            Round: _round,
            ServerNowMs: Now.ToUnixTimeMilliseconds(),
            Players: Summaries(),
            Roster: game.Setup.Roster,
            RosterIsAuto: true,
            PresetId: null,
            NightOrder: game.NightPlan,
            SetupIssues: game.Phase == Phase.Ended ? SetupIssuesFor(_members.Count) : [],
            Settings: Settings(),
            Countdown: CountdownNow(),
            SeatNames: game.Setup.Players,
            YourSeat: seat,
            StartingRole: seat is { } r ? game.StartingRole(r) : null,
            Step: StepNow(),
            Prompt: seat is { } p && !_paused && !Revealing ? game.GetPrompt(p) : null,
            Knowledge: seat is { } k
                ? game.Events.Where(e => e.Visibility.Kind == VisibilityKind.Private && e.Visibility.Seats.Contains(k)).ToList()
                : [],
            LockedCount: game.LockedCount,
            YourVote: seat is { } v && game.Phase is Phase.Voting or Phase.Ended ? game.SelectedVote(v) : null,
            YourVoteLocked: seat is { } l && game.IsLocked(l),
            Result: ResultNow(),
            Classic: classic,
            ReadyCount: ReadyCount,
            YouAreReady: seat is { } rs && IsReady(rs));
    }

    /// <summary>On the card screen: who has seen their card. By day: who wants to vote now.</summary>
    private int ReadyCount => Revealing ? _ready.Count : PhaseNow == Phase.Day ? _voteReady.Count : 0;

    private bool IsReady(int seat) => Revealing ? _ready.Contains(seat) : PhaseNow == Phase.Day && _voteReady.Contains(seat);

    /// <summary>The public part of a classic game's state.</summary>
    private static ClassicInfo ClassicNow(ClassicGame game) => new(
        game.Day, game.VoteRound, game.Living, game.Candidates, game.Deaths, game.Dawns);

    private TableView BuildTableView()
    {
        if (_classic is { } classic)
            return new TableView(
                Code, RoomPhaseNow, _paused, _round, Now.ToUnixTimeMilliseconds(), Summaries(), classic.Setup.Roster,
                classic.NightPlan, CountdownNow(), classic.Setup.Players, StepNow(), classic.LockedCount,
                classic.Phase == Phase.Voting ? classic.Living.Where(classic.IsLocked).ToList() : [],
                ResultNow(), ClassicNow(classic), ReadyCount);
        var roster = _game?.Setup.Roster ?? CurrentRoster(_members.Count);
        return new TableView(
            Code, RoomPhaseNow, _paused, _round, Now.ToUnixTimeMilliseconds(), Summaries(), roster,
            _game?.NightPlan ?? NightOrderOf(roster), CountdownNow(), _game?.Setup.Players ?? [], StepNow(),
            _game is { Phase: Phase.Voting or Phase.Ended } ? _game.LockedCount : 0,
            _game is { Phase: Phase.Voting } ? Enumerable.Range(0, _game.PlayerCount).Where(_game.IsLocked).ToList() : [],
            ResultNow(), ReadyCount: ReadyCount);
    }

    private RoomPhase RoomPhaseNow => Revealing ? RoomPhase.Reveal : PhaseNow switch
    {
        null => RoomPhase.Lobby,
        Phase.Night => RoomPhase.Night,
        Phase.Day => RoomPhase.Day,
        Phase.Voting => RoomPhase.Voting,
        _ => RoomPhase.Results,
    };

    private List<PlayerSummary> Summaries() =>
        _members.Select(m => new PlayerSummary(
            m.Id, m.Name, m.Id == _hostId, m.IsBot, m.Connected,
            Array.IndexOf(_seatPlayers, m.Id) is var s and >= 0 ? s : null,
            m.Waiting, m.Wins, m.Played)).ToList();

    private RoomSettings Settings()
    {
        var players = _game?.PlayerCount ?? _classic?.Living.Count ?? _members.Count;
        return new RoomSettings(DaySeconds(players), _daySecondsOverride is null, _options.VoteSeconds, _options.NightStepSeconds, _mode);
    }

    private Countdown? CountdownNow()
    {
        if (PhaseNow is not (Phase.Day or Phase.Voting)) return null;
        return _paused
            ? new Countdown(null, (long?)_pausedDeadline?.TotalMilliseconds)
            : new Countdown(_deadline?.ToUnixTimeMilliseconds(), null);
    }

    private StepInfo? StepNow() =>
        Revealing ? null
        : _game is { Phase: Phase.Night, CurrentStepRole: { } role }
            ? new StepInfo(_game.StepIndex, _game.NightPlan.Count, role, _overdueAnnounced && !_game.IsStepComplete)
            : _classic is { Phase: Phase.Night } c
                ? new StepInfo(0, 1, RoleId.Werewolf, _overdueAnnounced && !c.IsStepComplete)
                : null;

    private ResultInfo? ResultNow()
    {
        if (_classic is { Phase: Phase.Ended } c)
            return new ResultInfo(
                c.Outcome!, c.ReviewTable(), [], Enumerable.Range(0, c.PlayerCount).Select(_ => (IReadOnlyList<GameEvent>)[]).ToList(),
                c.Events.OfType<PlayerDied>().ToList(), []);
        if (_game is not { Phase: Phase.Ended, Outcome: { } outcome }) return null;
        var result = new ResultInfo(
            outcome,
            Review.Table(_game),
            Review.NightFrames(_game),
            Enumerable.Range(0, _game.PlayerCount).Select(s => Review.WhatTheyKnew(_game, s)).ToList(),
            _game.Events.OfType<PlayerDied>().ToList(),
            _game.Events.OfType<PlayerSaved>().ToList());
        // The night, one line per action (the replay's captions, without its opening deal and closing dawn).
        var beats = Nightglass.Web.Services.Replay.Build(result, _game.Setup.Players);
        return result with { Story = beats.Skip(1).Take(beats.Count - 2).Select(b => b.Line).ToList() };
    }

    // ── Internals ────────────────────────────────────────────────────────

    private bool GameInProgress => PhaseNow is { } phase && phase != Phase.Ended;

    private string? Run(Command command)
    {
        var result = _classic?.Execute(command) ?? _game!.Execute(command);
        if (result is CommandResult.Rejected r) return r.Reason;
        AfterGameChange();
        return Touched();
    }

    private void AfterGameChange()
    {
        SyncTimers();
        if ((_game?.Outcome ?? _classic?.Outcome) is { } outcome && PhaseNow == Phase.Ended && !_scored)
        {
            _scored = true;
            _deadline = _stepMinAt = _stepOverdueAt = null;
            for (var seat = 0; seat < _seatPlayers.Length; seat++)
            {
                if (Find(_seatPlayers[seat]) is not { } m) continue;
                m.Played++;
                if (outcome.Winners.Contains(seat)) m.Wins++;
            }
            foreach (var m in _members) m.Waiting = false;
        }
    }

    /// <summary>Start the right timer whenever the game enters a new phase or night step.</summary>
    private void SyncTimers()
    {
        if (PhaseNow is not { } phase) return;
        // A classic game goes round night, day and vote many times: its day and vote round are part of the key.
        var key = $"{_round}:{phase}:{(phase == Phase.Night ? _game?.StepIndex ?? 0 : -1)}:{_classic?.Day}:{_classic?.VoteRound}:{Revealing}";
        if (key == _timedKey) return;
        _timedKey = key;

        var now = Now;
        _phaseStartedAt = now;
        _overdueAnnounced = false;
        _deadline = _stepMinAt = _stepOverdueAt = null;
        switch (phase)
        {
            case Phase.Night when Revealing:
                break;   // no clock while everyone looks at their card
            case Phase.Night:
                _stepMinAt = now.AddSeconds(_options.NightStepSeconds);
                _stepOverdueAt = now.AddSeconds(_options.NightStepOverdueSeconds);
                break;
            case Phase.Day:
                _voteReady.Clear();
                _deadline = now.AddSeconds(DaySeconds(_game?.PlayerCount ?? _classic!.Living.Count));
                break;
            case Phase.Voting:
                _deadline = now.AddSeconds(_options.VoteSeconds);
                break;
        }
    }

    private int DaySeconds(int players) => _daySecondsOverride ?? _options.DefaultDaySeconds(players);

    private IReadOnlyList<RoleId> CurrentRoster(int players) =>
        _mode == GameMode.Classic ? ClassicRules.Roster(players)
        : _customRoster ?? Presets.Family(_presetId)?.For(players)?.Roster ?? [];

    private IReadOnlyList<SetupIssue> SetupIssuesFor(int players) =>
        _mode == GameMode.Classic ? ClassicRules.Validate(players) : SetupRules.Validate(players, CurrentRoster(players));

    private static IReadOnlyList<RoleId> NightOrderOf(IReadOnlyList<RoleId> roster) =>
        Roles.NightPlan(roster);

    private string? HostCheck(string playerId) => playerId == _hostId ? null : "Only the host can do that.";

    private string? BetweenGames() => GameInProgress ? "Finish or abandon the current game first." : null;

    private Member? Find(string? id) => id is null ? null : _members.FirstOrDefault(m => m.Id == id);

    private void Touch() => LastActivity = Now;

    private string? Touched()
    {
        Touch();
        return null;
    }

    private static string NewId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
    private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
}
