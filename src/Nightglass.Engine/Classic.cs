namespace Nightglass.Engine;

/// <summary>Which game a room plays: Nightglass's one night, or classic Werewolf over many nights and days.</summary>
public enum GameMode { OneNight, Classic }

/// <summary>Setup for classic Werewolf: Werewolves and Villagers only, the number of Werewolves set by the player count.</summary>
public static class ClassicRules
{
    public const int MinPlayers = 4;
    public const int MaxPlayers = SetupRules.MaxPlayers;

    public static int Werewolves(int players) => players switch
    {
        <= 5 => 1,
        <= 8 => 2,
        <= 11 => 3,
        _ => 4,
    };

    public static IReadOnlyList<RoleId> Roster(int players) =>
        Enumerable.Repeat(RoleId.Werewolf, Math.Min(players, Werewolves(players)))
            .Concat(Enumerable.Repeat(RoleId.Villager, Math.Max(0, players - Werewolves(players))))
            .ToList();

    public static IReadOnlyList<SetupIssue> Validate(int players) =>
        players is < MinPlayers or > MaxPlayers
            ? [new SetupIssue(IssueSeverity.Error, $"Classic games need {MinPlayers}–{MaxPlayers} players.")]
            : [];
}

/// <summary>One classic night's public news at dawn: who the wolves killed (or nobody), and every question asked
/// that night with the player named in answer, in a shuffled order and never saying who answered.</summary>
public sealed record ClassicDawn(int Day, int? Killed, IReadOnlyList<NightAnswer> Answers);

/// <summary>A night question and the player named in answer to it (anonymous).</summary>
public sealed record NightAnswer(string Question, int Seat);

/// <summary>
/// The night questions. While the Werewolves hunt, every other living player gets their own question about the
/// people at the table and names a player in answer. At dawn the village sees each question and its answer, never
/// who answered, and talks it over.
/// </summary>
public static class ClassicQuestions
{
    public static readonly IReadOnlyList<string> All =
    [
        "Who would keep a straight face while eliminating someone?",
        "Who is the hardest to read?",
        "Who is being suspiciously quiet?",
        "Who is talking a little too much?",
        "Who would make the most convincing werewolf?",
        "Who has the most innocent face at this table?",
        "Who would sell out the village for a warm loaf of bread?",
        "Who would talk their way out of the gallows?",
        "Who would you trust to guard your door tonight?",
        "Who would accuse their best friend to save themselves?",
        "Who would win a staring contest with a wolf?",
        "Who would panic first if the candles went out?",
        "Who is the best actor at this table?",
        "Who would hide the evidence best?",
        "Who would sleep straight through the hunt?",
        "Who would bribe the night watch?",
        "Who would survive longest alone in the woods?",
        "Who is most likely to howl at the moon?",
        "Who would forget which side they're on?",
        "Who would cheat at cards?",
        "Who would lie about something tiny for no reason?",
        "Who would you want on your side when the votes are counted?",
        "Who changed their story today?",
        "Who would leave the tavern last?",
        "Who would make the best spy?",
        "Who would crack first under questioning?",
        "Who would keep a secret forever?",
        "Who would blame the cat?",
        "Who has the best poker face?",
        "Who would be the first to flee the village?",
        "Who would bake a pie for a werewolf?",
        "Who would you never play cards against?",
    ];

    /// <summary>
    /// A player's question on a night. Everyone gets a different one each night (the bank is bigger than the largest
    /// table), and a player's question changes from night to night, in a seeded order.
    /// </summary>
    public static string For(ulong seed, int day, int seat, int players)
    {
        var order = Enumerable.Range(0, All.Count).ToList();
        new Rng(seed ^ 0x5155455354494F4EUL).Shuffle(order);
        return All[order[((Math.Max(1, day) - 1) * players + seat) % order.Count]];
    }
}

/// <summary>A death in a classic game. Roles stay hidden until the game ends.</summary>
public sealed record ClassicDeath(int Seat, int Day, bool ByVote);

/// <summary>
/// A finished vote: everyone's vote (by seat; Abstain for the dead), who was voted out, or the tied players who go
/// to a revote. Public: the phones show the tally once the vote closes.
/// </summary>
public sealed record ClassicVote(int Day, int Round, IReadOnlyList<VoteChoice> Votes, int? Out, IReadOnlyList<int> Tied);

/// <summary>Someone answers their night question by naming a player (everyone alive but the Werewolves).</summary>
public sealed record NameSuspect(int Seat, int Target) : PlayerCommand(Seat);

/// <summary>
/// Classic Werewolf: nights and days repeat until one side wins. Each night one Werewolf (a different one each night,
/// when there are several) chooses the victim while everyone else alive answers their own question about the players;
/// each day the living vote someone out, with one revote
/// between the tied if the vote ties. Roles are hidden until the end. Deterministic for a given seed and commands.
/// </summary>
public sealed class ClassicGame
{
    private readonly Rng _rng;
    private readonly List<GameEvent> _events = [];
    private readonly RoleId[] _roles;
    private readonly bool[] _alive;
    private readonly Dictionary<int, int> _wolfPicks = new();
    private readonly Dictionary<int, int> _suspects = new();
    private readonly List<ClassicDeath> _deaths = [];
    private readonly List<ClassicDawn> _dawns = [];
    private readonly List<ClassicVote> _voteLog = [];
    private VoteChoice[] _votes;
    private bool[] _locked;
    private readonly VoteChoice[] _lastVote;

    public GameSetup Setup { get; }
    public ulong Seed { get; }
    public int PlayerCount => Setup.Players.Count;
    public Phase Phase { get; private set; }
    /// <summary>1 on the first night and the day after it, 2 on the next night, and so on.</summary>
    public int Day { get; private set; } = 1;
    /// <summary>1 for a day's vote, 2 for the revote between the tied.</summary>
    public int VoteRound { get; private set; }
    /// <summary>Who can be voted for: every living player, or only the tied ones in a revote.</summary>
    public IReadOnlyList<int> Candidates { get; private set; } = [];
    public Outcome? Outcome { get; private set; }

    public IReadOnlyList<GameEvent> Events => _events;
    public IReadOnlyList<ClassicDeath> Deaths => _deaths;
    public IReadOnlyList<ClassicDawn> Dawns => _dawns;
    /// <summary>Every vote so far, in order (a revote is its own entry).</summary>
    public IReadOnlyList<ClassicVote> VoteLog => _voteLog;
    public IReadOnlyList<RoleId> NightPlan { get; } = [RoleId.Werewolf];
    public int StepIndex => 0;
    public RoleId? CurrentStepRole => Phase == Phase.Night ? RoleId.Werewolf : null;

    private ClassicGame(IReadOnlyList<string> players, ulong seed, IReadOnlyList<RoleId>? fixedDeal)
    {
        if (ClassicRules.Validate(players.Count).FirstOrDefault() is { } issue) throw new ArgumentException(issue.Message);
        Seed = seed;
        _rng = new Rng(seed);
        var deck = (fixedDeal ?? ClassicRules.Roster(players.Count)).ToList();
        if (deck.Count != players.Count || deck.Any(r => r is not (RoleId.Werewolf or RoleId.Villager)))
            throw new ArgumentException("A classic deal is one Werewolf or Villager card per player.");
        if (fixedDeal is null) _rng.Shuffle(deck);
        _roles = deck.ToArray();
        Setup = new GameSetup(players.ToArray(), ClassicRules.Roster(players.Count));
        _alive = Enumerable.Repeat(true, players.Count).ToArray();
        _votes = new VoteChoice[players.Count];
        _locked = new bool[players.Count];
        _lastVote = Enumerable.Repeat(VoteChoice.Abstain, players.Count).ToArray();

        Emit(new GameStarted(players.ToArray(), Setup.Roster.ToArray(), seed));
        for (var seat = 0; seat < PlayerCount; seat++)
            Emit(new RoleDealt(seat, _roles[seat]) { Visibility = Visibility.To(seat) });
        var wolves = Wolves().ToList();
        foreach (var w in wolves)
            Emit(new WerewolvesWoke(w, wolves.Where(o => o != w).ToArray()) { Visibility = Visibility.To(w) });
        Phase = Phase.Night;
    }

    public static ClassicGame Create(IReadOnlyList<string> players, ulong seed) => new(players, seed, null);

    /// <summary>For tests: deal <paramref name="deal"/> in seat order.</summary>
    public static ClassicGame CreateWithDeal(IReadOnlyList<string> players, IReadOnlyList<RoleId> deal, ulong seed = 1) =>
        new(players, seed, deal);

    // ── Queries ──────────────────────────────────────────────────────────

    public RoleId StartingRole(int seat) => _roles[seat];
    public bool IsAlive(int seat) => _alive[seat];
    public IReadOnlyList<int> Living => Enumerable.Range(0, PlayerCount).Where(s => _alive[s]).ToList();
    public bool IsWolf(int seat) => _roles[seat] == RoleId.Werewolf;
    private IEnumerable<int> Wolves() => Enumerable.Range(0, PlayerCount).Where(IsWolf);
    private IEnumerable<int> LivingWolves() => Wolves().Where(s => _alive[s]);

    /// <summary>Tonight's victim, once the choosing Werewolf has confirmed it. Only ever sent to Werewolves.</summary>
    public IReadOnlyDictionary<int, int> WolfPicks => _wolfPicks;

    /// <summary>
    /// The Werewolf who chooses tonight's victim. The pack takes turns: night by night it moves along the living
    /// wolves, starting from a seat set by the seed. Null outside the night.
    /// </summary>
    public int? Chooser
    {
        get
        {
            if (Phase != Phase.Night) return null;
            var wolves = LivingWolves().ToList();
            return wolves.Count == 0 ? null : wolves[(int)((Seed % (ulong)wolves.Count + (ulong)(Day - 1)) % (ulong)wolves.Count)];
        }
    }

    /// <summary>The seat's own question tonight: none for a Werewolf (they choose the victim) or the dead.</summary>
    public string? QuestionFor(int seat) =>
        Phase == Phase.Night && _alive[seat] && !IsWolf(seat) ? ClassicQuestions.For(Seed, Day, seat, PlayerCount) : null;

    /// <summary>The seat's own answer to tonight's question, if any.</summary>
    public int? SuspectOf(int seat) => _suspects.TryGetValue(seat, out var t) ? t : null;

    /// <summary>The choosing Werewolf has confirmed a victim, and everyone else alive but the wolves has answered.</summary>
    public bool IsStepComplete =>
        Phase == Phase.Night && AgreedVictim() is not null && Living.Where(s => !IsWolf(s)).All(_suspects.ContainsKey);

    private int? AgreedVictim() => Chooser is { } c && _wolfPicks.TryGetValue(c, out var v) ? v : null;

    /// <summary>
    /// Every living player gets the same kind of prompt at night (choose a player), so nobody can tell who's awake.
    /// For the choosing Werewolf it's the victim; for everyone else it's a decoy (the villagers' real choice is their
    /// night question).
    /// </summary>
    public Prompt? GetPrompt(int seat)
    {
        if (Phase != Phase.Night || !_alive[seat]) return null;
        return seat == Chooser
            ? new Prompt(PromptKind.ChoosePlayers, false, RoleId.Werewolf, RoleId.Werewolf, Count: 1)
            : new Prompt(PromptKind.ChoosePlayers, true, RoleId.Werewolf, Count: 1);
    }

    public bool IsLocked(int seat) => Phase is Phase.Voting or Phase.Ended && _locked[seat];
    public int LockedCount => Phase == Phase.Voting ? _locked.Count(l => l) : 0;
    public VoteChoice SelectedVote(int seat) => Phase == Phase.Voting ? _votes[seat] : _lastVote[seat];

    // ── Commands ─────────────────────────────────────────────────────────

    public CommandResult Execute(Command command)
    {
        var start = _events.Count;
        var error = command switch
        {
            ChoosePlayers c => ChooseVictim(c),
            NameSuspect c => Suspect(c),
            AdvanceNight => IsStepComplete ? EndNight(force: false) : "The night isn't over yet.",
            ForceAdvanceNight => Phase == Phase.Night ? EndNight(force: true) : "It is not night.",
            StartVoting => Phase == Phase.Day ? OpenVote(Living, 1) : "It is not day.",
            SelectVote c => Select(c),
            LockVote c => Lock(c),
            CloseVoting => Phase == Phase.Voting ? CloseVote() : "There is no vote to close.",
            _ => "That isn't part of a classic game.",
        };
        return error is null
            ? new CommandResult.Accepted(_events.Skip(start).ToList())
            : new CommandResult.Rejected(error);
    }

    private string? ChooseVictim(ChoosePlayers c)
    {
        if (Phase != Phase.Night) return "It is not night.";
        if (!IsWolf(c.Seat) || !_alive[c.Seat]) return "Only the Werewolves choose tonight's victim.";
        if (c.Seat != Chooser) return "Another Werewolf chooses tonight.";
        if (_wolfPicks.ContainsKey(c.Seat)) return "You've already chosen.";
        if (c.Targets.Count != 1) return "Choose one player.";
        var t = c.Targets[0];
        if (t < 0 || t >= PlayerCount || !_alive[t] || IsWolf(t)) return "Choose a living player who isn't a Werewolf.";
        _wolfPicks[c.Seat] = t;
        return null;
    }

    private string? Suspect(NameSuspect c)
    {
        if (Phase != Phase.Night) return "It is not night.";
        if (!_alive[c.Seat]) return "You're out of the game.";
        if (IsWolf(c.Seat)) return "Werewolves choose the victim instead.";
        if (c.Target == c.Seat || c.Target < 0 || c.Target >= PlayerCount || !_alive[c.Target]) return "Choose another living player.";
        _suspects[c.Seat] = c.Target;
        return null;
    }

    private string? EndNight(bool force)
    {
        // Forced (host skip or timeout) before the choosing Werewolf confirmed: nobody dies.
        var victim = AgreedVictim();
        // Every question with its answer, shuffled so the order never gives away who answered.
        var answers = _suspects.OrderBy(a => a.Key)
            .Select(a => new NightAnswer(ClassicQuestions.For(Seed, Day, a.Key, PlayerCount), a.Value)).ToList();
        new Rng(Seed ^ (ulong)Day * 0x9E3779B97F4A7C15UL).Shuffle(answers);
        _dawns.Add(new ClassicDawn(Day, victim, answers));
        _wolfPicks.Clear();
        _suspects.Clear();
        if (victim is { } v) Kill(v, byVote: false);
        if (CheckEnd()) return null;
        Phase = Phase.Day;
        Emit(new DayStarted());
        return null;
    }

    private string? OpenVote(IReadOnlyList<int> candidates, int round)
    {
        Phase = Phase.Voting;
        VoteRound = round;
        Candidates = candidates.ToList();
        _votes = Enumerable.Repeat(VoteChoice.Abstain, PlayerCount).ToArray();
        _locked = new bool[PlayerCount];
        Emit(new VotingStarted());
        return null;
    }

    private string? Select(SelectVote c)
    {
        if (Phase != Phase.Voting) return "Voting isn't open.";
        if (!_alive[c.Seat]) return "You're out of the game.";
        if (_locked[c.Seat]) return "Your vote is locked.";
        var ok = c.Choice.Kind switch
        {
            VoteKind.NoOne => true,
            VoteKind.Player => c.Choice.Seat != c.Seat && Candidates.Contains(c.Choice.Seat),
            _ => false,
        };
        if (!ok) return "You can't vote for that.";
        _votes[c.Seat] = c.Choice;
        return null;
    }

    private string? Lock(LockVote c)
    {
        if (Phase != Phase.Voting) return "Voting isn't open.";
        if (!_alive[c.Seat]) return "You're out of the game.";
        if (_votes[c.Seat].Kind == VoteKind.Abstain) return "Choose first.";
        _locked[c.Seat] = true;
        Emit(new VoteLocked(c.Seat, false) { Visibility = Visibility.Public });
        return Living.All(s => _locked[s]) ? Resolve() : null;
    }

    private string? CloseVote()
    {
        foreach (var s in Living.Where(s => !_locked[s]))
        {
            _locked[s] = true;
            Emit(new VoteLocked(s, true));
        }
        return Resolve();
    }

    /// <summary>
    /// The most-voted player is out. "No one" beating or tying the leader means nobody is. A tie between players
    /// goes to one revote between them; a second tie means nobody is voted out today.
    /// </summary>
    private string? Resolve()
    {
        for (var s = 0; s < PlayerCount; s++) _lastVote[s] = _votes[s];
        Emit(new VotesRevealed(_votes.ToArray()));
        var counts = _votes.Where(v => v.Kind == VoteKind.Player).GroupBy(v => v.Seat).Select(g => (Seat: g.Key, N: g.Count())).ToList();
        var noOne = _votes.Count(v => v.Kind == VoteKind.NoOne);
        var top = counts.Count == 0 ? 0 : counts.Max(x => x.N);
        var leaders = counts.Where(x => x.N == top).Select(x => x.Seat).OrderBy(s => s).ToList();

        var votes = _votes.ToArray();
        if (top == 0 || noOne >= top)
        {
            _voteLog.Add(new ClassicVote(Day, VoteRound, votes, null, []));
            return NextNight();
        }
        if (leaders.Count == 1)
        {
            _voteLog.Add(new ClassicVote(Day, VoteRound, votes, leaders[0], []));
            Kill(leaders[0], byVote: true);
            return CheckEnd() ? null : NextNight();
        }
        _voteLog.Add(new ClassicVote(Day, VoteRound, votes, null, VoteRound == 1 ? leaders : []));
        return VoteRound == 1 ? OpenVote(leaders, 2) : NextNight();
    }

    private string? NextNight()
    {
        Day++;
        VoteRound = 0;
        Candidates = [];
        Phase = Phase.Night;
        return null;
    }

    private void Kill(int seat, bool byVote)
    {
        _alive[seat] = false;
        _deaths.Add(new ClassicDeath(seat, Day, byVote));
        Emit(new PlayerDied(seat, byVote ? DeathCause.Vote : DeathCause.Wolves, null));
    }

    /// <summary>The village wins when no Werewolf lives; the wolves when they're at least as many as everyone else.</summary>
    private bool CheckEnd()
    {
        var wolves = LivingWolves().Count();
        var others = Living.Count - wolves;
        Team? winner = wolves == 0 ? Team.Village : wolves >= others ? Team.Wolves : null;
        if (winner is not { } team) return false;
        Phase = Phase.Ended;
        var winners = Enumerable.Range(0, PlayerCount).Where(s => (IsWolf(s) ? Team.Wolves : Team.Village) == team).ToList();
        Outcome = new Outcome(_roles.ToArray(), [], _deaths.Select(d => d.Seat).ToList(), winners, [team]);
        Emit(new GameEnded(Outcome));
        return true;
    }

    // ── Review ───────────────────────────────────────────────────────────

    /// <summary>The results table: everyone's role (revealed now), their last vote, whether they died and won.</summary>
    public IReadOnlyList<ReviewRow> ReviewTable()
    {
        if (Outcome is not { } o) throw new InvalidOperationException("The review is only available after the game ends.");
        return Enumerable.Range(0, PlayerCount).Select(s => new ReviewRow(
            s, Setup.Players[s], _roles[s], _roles[s], _lastVote[s], !_alive[s], o.Winners.Contains(s))).ToList();
    }

    private void Emit(GameEvent e) => _events.Add(e with { Sequence = _events.Count });
}

/// <summary>Random legal play for classic games: dev-mode bots and simulation tests.</summary>
public static class ClassicBot
{
    /// <summary>A bot's night: the choosing Werewolf picks the victim; anyone else but the wolves answers their
    /// question.</summary>
    public static IEnumerable<Command> Night(ClassicGame game, int seat, Rng rng)
    {
        if (game.Phase != Phase.Night || !game.IsAlive(seat)) yield break;
        if (!game.IsWolf(seat) && game.SuspectOf(seat) is null)
        {
            var others = game.Living.Where(s => s != seat).ToList();
            if (others.Count > 0) yield return new NameSuspect(seat, others[rng.Next(others.Count)]);
        }
        if (seat == game.Chooser && !game.WolfPicks.ContainsKey(seat))
        {
            var prey = game.Living.Where(s => !game.IsWolf(s)).ToList();
            if (prey.Count > 0) yield return new ChoosePlayers(seat, [prey[rng.Next(prey.Count)]]);
        }
    }

    public static VoteChoice Vote(ClassicGame game, int seat, Rng rng)
    {
        var options = game.Candidates.Where(s => s != seat).ToList();
        if (options.Count == 0 || rng.Next(6) == 0) return VoteChoice.NoOne;
        return VoteChoice.For(options[rng.Next(options.Count)]);
    }

    public static ClassicGame PlayRandomGame(IReadOnlyList<string> players, ulong seed, ulong botSeed)
    {
        var game = ClassicGame.Create(players, seed);
        var rng = new Rng(botSeed);
        for (var guard = 0; game.Phase != Phase.Ended && guard < 10_000; guard++)
        {
            switch (game.Phase)
            {
                case Phase.Night:
                    foreach (var seat in game.Living.ToList())
                        foreach (var c in Night(game, seat, rng).ToList()) game.Execute(c);
                    game.Execute(game.IsStepComplete ? new AdvanceNight() : new ForceAdvanceNight());
                    break;
                case Phase.Day:
                    game.Execute(new StartVoting());
                    break;
                case Phase.Voting:
                    foreach (var seat in game.Living.ToList())
                    {
                        game.Execute(new SelectVote(seat, Vote(game, seat, rng)));
                        game.Execute(new LockVote(seat));
                        if (game.Phase != Phase.Voting) break;
                    }
                    break;
            }
        }
        return game;
    }
}
