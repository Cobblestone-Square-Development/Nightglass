using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Nightglass.Engine.Tests")]

namespace Nightglass.Engine;

/// <summary>
/// One round of Nightglass. Deterministic: the same setup, seed and command sequence always produce the same events,
/// so any game can be replayed exactly. The server owns a Game and only ever sends players what
/// <see cref="VisibleEvents"/> and <see cref="GetPrompt"/> return for their seat.
/// </summary>
public sealed class Game
{
    private enum ActorStatus { Pending, AwaitingDecision, Done }

    private sealed class Step(RoleId role, List<int> originals, int? mimic, bool mimicSeparate)
    {
        public RoleId Role { get; } = role;
        public List<int> Originals { get; } = originals;
        public int? Mimic { get; } = mimic;
        public bool MimicSeparate { get; } = mimicSeparate;
        public Dictionary<int, ActorStatus> Status { get; } = new();
        public Dictionary<int, int> PickpocketTargets { get; } = new();

        public IEnumerable<int> Actors => Mimic is { } m ? Originals.Append(m) : Originals;
        public bool OriginalsDone => Originals.All(s => Status[s] == ActorStatus.Done);
        public bool IsComplete => Actors.All(s => Status[s] == ActorStatus.Done);
    }

    private readonly Rng _rng;
    private readonly List<GameEvent> _events = [];
    private readonly List<Command> _commandLog = [];
    private readonly Card[] _cards;
    private readonly int[] _playerCards;
    private readonly int[] _centerCards;
    private readonly RoleId[] _startingRoles;
    private readonly int? _mimicSeat;
    private RoleId? _mimicCopy;
    private readonly List<CardBond> _bonds = [];
    private Step? _step;
    private VoteChoice[] _votes = [];
    private bool[] _locked = [];

    public GameSetup Setup { get; }
    public ulong Seed { get; }
    public int PlayerCount => Setup.Players.Count;
    public Phase Phase { get; private set; }
    public IReadOnlyList<RoleId> NightPlan { get; }
    public int StepIndex { get; private set; }
    public Outcome? Outcome { get; private set; }

    public IReadOnlyList<GameEvent> Events => _events;
    public IReadOnlyList<Command> CommandLog => _commandLog;

    private Game(GameSetup setup, ulong seed, IReadOnlyList<RoleId>? fixedDeal = null)
    {
        var issues = SetupRules.Validate(setup.Players.Count, setup.Roster);
        var errors = issues.Where(i => i.Severity == IssueSeverity.Error).Select(i => i.Message).ToList();
        if (errors.Count > 0) throw new ArgumentException(string.Join(" ", errors), nameof(setup));

        Setup = setup;
        Seed = seed;
        _rng = new Rng(seed);

        var deck = setup.Roster.ToList();
        if (fixedDeal is null) _rng.Shuffle(deck);
        else if (fixedDeal.Order().SequenceEqual(deck.Order())) deck = fixedDeal.ToList();
        else throw new ArgumentException("A fixed deal must be a permutation of the roster.", nameof(fixedDeal));
        _cards = deck.Select((role, id) => new Card(id, role)).ToArray();
        _playerCards = Enumerable.Range(0, PlayerCount).ToArray();
        _centerCards = Enumerable.Range(PlayerCount, SetupRules.CenterCards).ToArray();
        _startingRoles = _playerCards.Select(id => _cards[id].Role).ToArray();
        _mimicSeat = Array.IndexOf(_startingRoles, RoleId.Mimic) is var m and >= 0 ? m : null;

        NightPlan = Roles.NightPlan(setup.Roster);

        Emit(new GameStarted(setup.Players.ToArray(), setup.Roster.ToArray(), seed));
        for (var seat = 0; seat < PlayerCount; seat++)
            Emit(new RoleDealt(seat, _startingRoles[seat]) { Visibility = Visibility.To(seat) });
        Emit(new CenterDealt(_centerCards.Select(id => _cards[id].Role).ToArray()) { Visibility = Visibility.Hidden });

        Phase = Phase.Night;
        if (NightPlan.Count == 0) StartDay();
        else BeginStep(0);
    }

    public static Game Create(GameSetup setup, ulong seed) => new(setup, seed);

    /// <summary>For tests and tools: deal <paramref name="deal"/> in order (players first, then the 3 center cards).</summary>
    public static Game CreateWithDeal(GameSetup setup, IReadOnlyList<RoleId> deal, ulong seed = 1) => new(setup, seed, deal);

    internal static Game CreateDealt(IReadOnlyList<string> players, IReadOnlyList<RoleId> deal, ulong seed = 1) =>
        CreateWithDeal(new GameSetup(players, deal), deal, seed);

    /// <summary>Rebuild a game from its seed and command log (bug reports become test cases).</summary>
    public static Game Replay(GameSetup setup, ulong seed, IEnumerable<Command> commands)
    {
        var game = new Game(setup, seed);
        foreach (var command in commands)
            if (game.Execute(command) is CommandResult.Rejected r)
                throw new InvalidOperationException($"Replay diverged at {command}: {r.Reason}");
        return game;
    }

    // ── Queries ──────────────────────────────────────────────────────────

    public RoleId StartingRole(int seat) => _startingRoles[seat];

    public RoleId? CurrentStepRole => Phase == Phase.Night ? _step?.Role : null;

    public bool IsStepComplete => _step?.IsComplete ?? false;

    /// <summary>Events a player may see. Everything becomes visible once the game has ended.</summary>
    public IReadOnlyList<GameEvent> VisibleEvents(int seat) =>
        Phase == Phase.Ended ? _events : _events.Where(e => e.Visibility.IsVisibleTo(seat)).ToList();

    /// <summary>Events for the shared table screen.</summary>
    public IReadOnlyList<GameEvent> PublicEvents() =>
        Phase == Phase.Ended ? _events : _events.Where(e => e.Visibility.Kind == VisibilityKind.Public).ToList();

    public bool IsLocked(int seat) => Phase is Phase.Voting or Phase.Ended && _locked[seat];
    public int LockedCount => _locked.Count(l => l);

    /// <summary>The seat's own current selection. Never send another seat's selection to a client.</summary>
    public VoteChoice SelectedVote(int seat) => Phase is Phase.Voting or Phase.Ended ? _votes[seat] : VoteChoice.Abstain;

    internal Card CardAt(SlotRef slot) =>
        _cards[slot.Kind == SlotKind.Player ? _playerCards[slot.Index] : _centerCards[slot.Index]];

    /// <summary>The night prompt for a seat, or null outside the night.</summary>
    public Prompt? GetPrompt(int seat)
    {
        if (Phase != Phase.Night || _step is null) return null;
        var step = _step;
        if (!step.Actors.Contains(seat) || !CanAct(seat)) return Decoy(step.Role);

        var role = step.Role;
        return role switch
        {
            RoleId.Mimic => new Prompt(PromptKind.ChoosePlayers, false, role, role, Count: 1),
            RoleId.Werewolf when IsLoneWolf(step, seat) =>
                new Prompt(PromptKind.ChooseCenter, false, role, role, Count: 1, CanPass: true),
            RoleId.Werewolf => new Prompt(PromptKind.ChooseCenter, false, role, NightRole(seat), Count: 1, Blind: true),
            RoleId.Henchman or RoleId.Sibling or RoleId.Sleepwalker or RoleId.WolfShaman or RoleId.ApprenticeJester =>
                new Prompt(PromptKind.Acknowledge, false, role, role),
            RoleId.Matchmaker =>
                new Prompt(PromptKind.ChoosePlayers, false, role, role, Count: 2, AllowSelf: true, CanPass: true),
            RoleId.Seer => new Prompt(PromptKind.ChoosePlayers, false, role, role, Count: 1, CanPass: true),
            RoleId.Gravedigger => new Prompt(PromptKind.ChooseCenter, false, role, role, Count: 2, CanPass: true),
            RoleId.Pickpocket when step.Status[seat] == ActorStatus.AwaitingDecision =>
                new Prompt(PromptKind.PickpocketDecide, false, role, role, CanPass: true,
                    PickpocketTarget: step.PickpocketTargets[seat],
                    PickpocketSeen: CardAt(SlotRef.Player(step.PickpocketTargets[seat])).Effective),
            RoleId.Pickpocket => new Prompt(PromptKind.ChoosePlayers, false, role, role, Count: 1, CanPass: true),
            RoleId.Meddler => new Prompt(PromptKind.ChoosePlayers, false, role, role, Count: 2, CanPass: true),
            RoleId.Weathervane => new Prompt(PromptKind.ChooseDirection, false, role, role, CanPass: true),
            RoleId.NightWatch =>
                new Prompt(PromptKind.ChoosePlayers, false, role, role, Count: 1, AllowSelf: true, CanPass: true),
            _ => throw new InvalidOperationException($"{role} has no night step."),
        };
    }

    private static Prompt Decoy(RoleId stepRole) => stepRole switch
    {
        RoleId.Werewolf => new Prompt(PromptKind.ChooseCenter, true, stepRole, Count: 1),
        RoleId.Gravedigger => new Prompt(PromptKind.ChooseCenter, true, stepRole, Count: 2),
        RoleId.Meddler => new Prompt(PromptKind.ChoosePlayers, true, stepRole, Count: 2),
        RoleId.Weathervane => new Prompt(PromptKind.ChooseDirection, true, stepRole),
        RoleId.NightWatch => new Prompt(PromptKind.ChoosePlayers, true, stepRole, Count: 1, AllowSelf: true),
        RoleId.Matchmaker => new Prompt(PromptKind.ChoosePlayers, true, stepRole, Count: 2, AllowSelf: true),
        RoleId.Henchman or RoleId.Sibling or RoleId.Sleepwalker or RoleId.WolfShaman or RoleId.ApprenticeJester =>
            new Prompt(PromptKind.Acknowledge, true, stepRole),
        _ => new Prompt(PromptKind.ChoosePlayers, true, stepRole, Count: 1),
    };

    private bool CanAct(int seat)
    {
        var step = _step!;
        if (!step.Status.TryGetValue(seat, out var status) || status == ActorStatus.Done) return false;
        // A Mimic copying a card-moving role goes after the original, so the order of moves is well defined.
        return !(seat == step.Mimic && step.MimicSeparate && !step.OriginalsDone);
    }

    /// <summary>The role a seat acts as tonight: its dealt role, or what the Mimic copied.</summary>
    private RoleId NightRole(int seat) => seat == _mimicSeat && _mimicCopy is { } copy ? copy : _startingRoles[seat];

    /// <summary>A real Werewolf with nobody else in the wolf step (a Spy there means it isn't alone).</summary>
    private bool IsLoneWolf(Step step, int seat) =>
        step.Role == RoleId.Werewolf && step.Actors.Count() == 1 && NightRole(seat) == RoleId.Werewolf;

    private int[] SeatsWithNightRole(RoleId role) =>
        Enumerable.Range(0, PlayerCount).Where(s => NightRole(s) == role).ToArray();

    // ── Commands ─────────────────────────────────────────────────────────

    public CommandResult Execute(Command command)
    {
        var start = _events.Count;
        var error = command switch
        {
            SelectVote c => HandleSelectVote(c),
            LockVote c => HandleLockVote(c),
            PlayerCommand c => HandleNight(c),
            AdvanceNight => HandleAdvance(force: false),
            ForceAdvanceNight => HandleAdvance(force: true),
            StartVoting => HandleStartVoting(),
            CloseVoting => HandleCloseVoting(),
            _ => $"Unknown command {command.GetType().Name}.",
        };
        if (error is not null) return new CommandResult.Rejected(error);
        _commandLog.Add(command);
        return new CommandResult.Accepted(_events.Skip(start).ToList());
    }

    private string? HandleNight(PlayerCommand cmd)
    {
        if (Phase != Phase.Night || _step is null) return "It is not night.";
        if (!IsSeat(cmd.Seat)) return "Unknown seat.";
        if (!CanAct(cmd.Seat)) return "It is not your turn.";

        var step = _step;
        var seat = cmd.Seat;
        var role = step.Role;
        var status = step.Status[seat];
        var others = (int t) => IsSeat(t) && t != seat;

        if (cmd is Pass)
        {
            if (role is RoleId.Mimic or RoleId.Henchman or RoleId.Sibling or RoleId.Sleepwalker or RoleId.WolfShaman
                    or RoleId.ApprenticeJester ||
                (role == RoleId.Werewolf && !IsLoneWolf(step, seat)))
                return "This action can't be skipped.";
            if (status == ActorStatus.AwaitingDecision) return Decide(step, seat, swap: false);
            Emit(new ActionSkipped(seat, NightRole(seat), Forced: false) { Visibility = Visibility.To(seat) });
            return Done(step, seat);
        }

        switch (role, cmd)
        {
            case (RoleId.Mimic, ChoosePlayers { Targets: [var t] }) when others(t):
            {
                var copied = CardAt(SlotRef.Player(t)).Effective;
                var mimicCardId = _playerCards[seat];
                _cards[mimicCardId] = _cards[mimicCardId] with { Mimicked = copied };
                _mimicCopy = copied;
                Emit(new MimicCopied(seat, t, copied) { Visibility = Visibility.To(seat) });
                return Done(step, seat);
            }
            case (RoleId.Werewolf, ChooseCenter { Indices: [var i] }) when IsLoneWolf(step, seat) && IsCenter(i):
                View(seat, role, SlotRef.Center(i));
                return Done(step, seat);
            case (RoleId.Werewolf, ChooseCenter { Indices: [var i] }) when IsCenter(i):
                // Paired wolves (and the Spy) tap a card only to look like a lone wolf; they see nothing.
            case (RoleId.Henchman or RoleId.Sibling or RoleId.WolfShaman or RoleId.ApprenticeJester, Acknowledge):
                return Done(step, seat);
            case (RoleId.Matchmaker, ChoosePlayers { Targets: [var a, var b] }) when IsSeat(a) && IsSeat(b) && a != b:
                // The bond goes on the cards, so it moves with them if they're swapped later in the night.
                _bonds.Add(new CardBond(_playerCards[a], _playerCards[b]));
                Emit(new PlayersBound(seat, role, a, b) { Visibility = Visibility.To(seat) });
                return Done(step, seat);
            case (RoleId.Seer, ChoosePlayers { Targets: [var t] }) when others(t):
                View(seat, role, SlotRef.Player(t));
                return Done(step, seat);
            case (RoleId.Gravedigger, ChooseCenter { Indices: [var a, var b] }) when IsCenter(a) && IsCenter(b) && a != b:
                View(seat, role, SlotRef.Center(a));
                View(seat, role, SlotRef.Center(b));
                return Done(step, seat);
            case (RoleId.Pickpocket, ChoosePlayers { Targets: [var t] }) when status == ActorStatus.Pending && others(t):
                View(seat, role, SlotRef.Player(t));
                step.Status[seat] = ActorStatus.AwaitingDecision;
                step.PickpocketTargets[seat] = t;
                return null;
            case (RoleId.Pickpocket, PickpocketDecide d) when status == ActorStatus.AwaitingDecision:
                return Decide(step, seat, d.Swap);
            case (RoleId.Meddler, ChoosePlayers { Targets: [var a, var b] }) when others(a) && others(b) && a != b:
                Swap(SlotRef.Player(a), SlotRef.Player(b));
                Emit(new CardsSwapped(seat, role, SlotRef.Player(a), SlotRef.Player(b)) { Visibility = Visibility.To(seat) });
                return Done(step, seat);
            case (RoleId.Weathervane, TurnWind t):
            {
                Seating.Apply(_playerCards, Seating.WindMoves(PlayerCount, seat, t.Clockwise));
                Emit(new WindTurned(seat, role, t.Clockwise) { Visibility = Visibility.To(seat) });
                return Done(step, seat);
            }
            case (RoleId.Sleepwalker, Acknowledge):
            {
                var choices = Enumerable.Range(0, PlayerCount).Where(s => s != seat).ToArray();
                var target = choices[_rng.Next(choices.Length)];
                Swap(SlotRef.Player(seat), SlotRef.Player(target));
                Emit(new CardsSwapped(seat, role, SlotRef.Player(seat), SlotRef.Player(target)) { Visibility = Visibility.Hidden });
                Emit(new Sleepwalked(seat, role) { Visibility = Visibility.To(seat) });
                return Done(step, seat);
            }
            case (RoleId.NightWatch, ChoosePlayers { Targets: [var t] }) when IsSeat(t):
                View(seat, role, SlotRef.Player(t));
                return Done(step, seat);
            default:
                return $"That isn't a valid {Roles.Get(role).Name} action.";
        }
    }

    private string? Decide(Step step, int seat, bool swap)
    {
        var target = step.PickpocketTargets[seat];
        if (swap)
        {
            Swap(SlotRef.Player(seat), SlotRef.Player(target));
            Emit(new CardsSwapped(seat, step.Role, SlotRef.Player(seat), SlotRef.Player(target)) { Visibility = Visibility.To(seat) });
        }
        else
        {
            Emit(new PickpocketKept(seat, step.Role, target) { Visibility = Visibility.To(seat) });
        }
        return Done(step, seat);
    }

    private static string? Done(Step step, int seat)
    {
        step.Status[seat] = ActorStatus.Done;
        return null;
    }

    private string? HandleAdvance(bool force)
    {
        if (Phase != Phase.Night || _step is null) return "It is not night.";
        var step = _step;
        if (!force && !step.IsComplete) return "Someone is still acting.";

        // Visit in order so a waiting Mimic is skipped after the original.
        foreach (var seat in step.Actors.ToList())
        {
            if (step.Status[seat] == ActorStatus.Done) continue;
            if (step.Status[seat] == ActorStatus.AwaitingDecision)
            {
                Decide(step, seat, swap: false);
                continue;
            }
            Emit(new ActionSkipped(seat, NightRole(seat), Forced: true) { Visibility = Visibility.To(seat) });
            step.Status[seat] = ActorStatus.Done;
        }

        Emit(new NightStepEnded(StepIndex, step.Role));
        if (StepIndex + 1 < NightPlan.Count) BeginStep(StepIndex + 1);
        else StartDay();
        return null;
    }

    private void BeginStep(int index)
    {
        StepIndex = index;
        var role = NightPlan[index];
        // The Spy wakes in the Werewolf step, so a step's actors are everyone whose role acts in it.
        var originals = Enumerable.Range(0, PlayerCount).Where(s => Roles.StepOf(_startingRoles[s]) == role).ToList();
        int? mimic = role != RoleId.Mimic && _mimicCopy is { } copy && Roles.StepOf(copy) == role ? _mimicSeat : null;
        var step = new Step(role, originals, mimic, Roles.Get(role).MovesCards);
        foreach (var seat in step.Actors) step.Status[seat] = ActorStatus.Pending;
        _step = step;

        Emit(new NightStepStarted(index, NightPlan.Count, role));

        // Information that is simply revealed when the role wakes.
        var actors = step.Actors.ToList();
        switch (role)
        {
            case RoleId.Werewolf:
                // Everyone in the step sees everyone else, so the wolves can't tell a Spy from a Werewolf.
                // Werewolves first, so the log (and the replay) reads "the wolves woke, and a Spy with them".
                foreach (var s in actors.OrderBy(a => NightRole(a) == RoleId.Spy))
                {
                    var others = actors.Where(o => o != s).Order().ToArray();
                    Emit(NightRole(s) == RoleId.Spy
                        ? new SpyWoke(s, others) { Visibility = Visibility.To(s) }
                        : new WerewolvesWoke(s, others) { Visibility = Visibility.To(s) });
                }
                break;
            case RoleId.Henchman:
                var wolves = WolfWakers();
                foreach (var s in actors)
                    Emit(new HenchmanSawWolves(s, wolves) { Visibility = Visibility.To(s) });
                break;
            case RoleId.WolfShaman:
                var realWolves = SeatsWithNightRole(RoleId.Werewolf);
                var spies = SeatsWithNightRole(RoleId.Spy);
                foreach (var s in actors)
                    Emit(new ShamanSaw(s, realWolves, spies) { Visibility = Visibility.To(s) });
                break;
            case RoleId.ApprenticeJester:
                var jesters = SeatsWithNightRole(RoleId.Jester);
                foreach (var s in actors)
                    Emit(new ApprenticeSawJester(s, jesters) { Visibility = Visibility.To(s) });
                break;
            case RoleId.Sibling:
                foreach (var s in actors)
                    Emit(new SiblingsWoke(s, actors.Where(o => o != s).ToArray()) { Visibility = Visibility.To(s) });
                break;
        }
    }

    /// <summary>Everyone who woke in the Werewolf step: the Werewolves and any Spy.</summary>
    private int[] WolfWakers() =>
        !NightPlan.Contains(RoleId.Werewolf) ? []
        : Enumerable.Range(0, PlayerCount).Where(s => Roles.StepOf(NightRole(s)) == RoleId.Werewolf).ToArray();

    private void StartDay()
    {
        _step = null;
        Phase = Phase.Day;
        Emit(new DayStarted());
    }

    private string? HandleStartVoting()
    {
        if (Phase != Phase.Day) return "It is not day.";
        Phase = Phase.Voting;
        _votes = Enumerable.Repeat(VoteChoice.Abstain, PlayerCount).ToArray();
        _locked = new bool[PlayerCount];
        Emit(new VotingStarted());
        return null;
    }

    private string? HandleSelectVote(SelectVote c)
    {
        if (Phase != Phase.Voting) return "Voting is not open.";
        if (!IsSeat(c.Seat)) return "Unknown seat.";
        if (_locked[c.Seat]) return "Your vote is locked.";
        switch (c.Choice.Kind)
        {
            case VoteKind.Abstain: return "Choose a player or No one.";
            case VoteKind.Player when !IsSeat(c.Choice.Seat): return "Unknown seat.";
            case VoteKind.Player when c.Choice.Seat == c.Seat: return "You can't vote for yourself.";
        }
        _votes[c.Seat] = c.Choice;
        return null;
    }

    private string? HandleLockVote(LockVote c)
    {
        if (Phase != Phase.Voting) return "Voting is not open.";
        if (!IsSeat(c.Seat)) return "Unknown seat.";
        if (_locked[c.Seat]) return "Your vote is already locked.";
        if (_votes[c.Seat].Kind == VoteKind.Abstain) return "Choose before locking.";
        _locked[c.Seat] = true;
        Emit(new VoteLocked(c.Seat, Automatic: false));
        if (_locked.All(l => l)) ResolveVotes();
        return null;
    }

    private string? HandleCloseVoting()
    {
        if (Phase != Phase.Voting) return "Voting is not open.";
        for (var s = 0; s < PlayerCount; s++)
        {
            if (_locked[s]) continue;
            _locked[s] = true;
            Emit(new VoteLocked(s, Automatic: true));
        }
        ResolveVotes();
        return null;
    }

    private void ResolveVotes()
    {
        Emit(new VotesRevealed(_votes.ToArray()));
        var finals = Enumerable.Range(0, PlayerCount).Select(s => CardAt(SlotRef.Player(s)).Effective).ToArray();

        // A Protector's vote target can't die, from the vote or anything it sets off.
        var protectedBy = new Dictionary<int, int>();
        for (var s = 0; s < PlayerCount; s++)
            if (finals[s] == RoleId.Protector && _votes[s] is { Kind: VoteKind.Player, Seat: var t })
                protectedBy.TryAdd(t, s);

        var dead = new List<int>();
        var saved = new HashSet<int>();
        void Kill(int seat, DeathCause cause, int? by)
        {
            if (dead.Contains(seat)) return;
            if (protectedBy.TryGetValue(seat, out var protector))
            {
                if (saved.Add(seat)) Emit(new PlayerSaved(seat, protector));
                return;
            }
            dead.Add(seat);
            Emit(new PlayerDied(seat, cause, by));
        }

        foreach (var seat in VoteResolver.Deaths(_votes)) Kill(seat, DeathCause.Vote, null);

        // Death chains: a dead Hunter's vote target dies, whoever holds a card bound to a dead player's card dies,
        // and so on.
        for (var i = 0; i < dead.Count; i++)
        {
            var d = dead[i];
            if (finals[d] == RoleId.Hunter && _votes[d] is { Kind: VoteKind.Player, Seat: var target })
                Kill(target, DeathCause.Hunter, d);
            foreach (var bond in _bonds.Where(b => b.Has(_playerCards[d])))
                if (Array.IndexOf(_playerCards, bond.Other(_playerCards[d])) is var partner and >= 0)
                    Kill(partner, DeathCause.Bond, d);
        }

        var center = _centerCards.Select(id => _cards[id].Effective).ToArray();
        Outcome = WinResolver.Resolve(finals, center, dead);
        Phase = Phase.Ended;
        Emit(new GameEnded(Outcome));
    }

    // ── Helpers ──────────────────────────────────────────────────────────

    private bool IsSeat(int seat) => seat >= 0 && seat < PlayerCount;
    private static bool IsCenter(int index) => index is >= 0 and < SetupRules.CenterCards;

    private void View(int seat, RoleId actingAs, SlotRef slot) =>
        Emit(new CardViewed(seat, actingAs, slot, CardAt(slot).Effective) { Visibility = Visibility.To(seat) });

    private void Swap(SlotRef a, SlotRef b)
    {
        ref var x = ref SlotCell(a);
        ref var y = ref SlotCell(b);
        (x, y) = (y, x);
    }

    private ref int SlotCell(SlotRef slot) =>
        ref slot.Kind == SlotKind.Player ? ref _playerCards[slot.Index] : ref _centerCards[slot.Index];

    private void Emit(GameEvent e) => _events.Add(e with { Sequence = _events.Count });
}
