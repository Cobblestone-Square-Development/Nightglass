namespace Nightglass.Web.Services;

// The mini games on a phone that isn't up at night. They run entirely on the phone: nothing here is ever sent to the
// server. The state outlives the screen, so a game is where you left it after your own turn.

/// <summary>Hand cricket, one wicket each: matching numbers is out, anything else scores for whoever is batting.</summary>
public sealed class HandCricket(Random random, TimeProvider time)
{
    private DateTimeOffset _endedAt;

    public bool YourInnings { get; private set; } = true;
    public int Score { get; private set; }
    /// <summary>What they need to pass you, while they're batting.</summary>
    public int? Target { get; private set; }
    public bool Over { get; private set; }
    public int? Yours { get; private set; }
    public int? Theirs { get; private set; }

    public string? Result => !Over ? null : Score >= Target ? "you lose" : Score < Target - 1 ? "you win" : "tie";

    public void Play(int number)
    {
        if (Over)
        {
            if (time.GetUtcNow() - _endedAt < TimeSpan.FromSeconds(1)) return;   // a quick extra tap keeps the result
            (YourInnings, Score, Target, Over) = (true, 0, null, false);
        }
        var theirs = random.Next(1, 7);
        (Yours, Theirs) = (number, theirs);
        if (number == theirs)
        {
            if (YourInnings) (Target, Score, YourInnings) = (Score + 1, 0, false);
            else Over = true;
        }
        else
        {
            Score += YourInnings ? number : theirs;
            if (!YourInnings && Score >= Target) Over = true;
        }
        if (Over) _endedAt = time.GetUtcNow();
    }
}

/// <summary>Rock, paper, scissors, lizard, Spock.</summary>
public sealed class HandShapes(Random random)
{
    public sealed record Hand(string Name, string Icon, string[] Beats);

    public static readonly IReadOnlyList<Hand> All =
    [
        new("rock", "🪨", ["scissors", "lizard"]),
        new("paper", "📄", ["rock", "spock"]),
        new("scissors", "✂️", ["paper", "lizard"]),
        new("lizard", "🦎", ["paper", "spock"]),
        new("spock", "🖖", ["rock", "scissors"]),
    ];

    public int Wins { get; private set; }
    public int Losses { get; private set; }
    public int? Yours { get; private set; }
    public int? Theirs { get; private set; }
    public string? Result { get; private set; }

    public void Throw(int hand)
    {
        var theirs = random.Next(All.Count);
        (Yours, Theirs) = (hand, theirs);
        Result = hand == theirs ? "tie" : All[hand].Beats.Contains(All[theirs].Name) ? "you win" : "you lose";
        if (Result == "you win") Wins++;
        if (Result == "you lose") Losses++;
    }
}

/// <summary>
/// The vanishing card: five go in, one burns, four come out. None of the four was there before, but each is a near miss
/// for one that was (same rank in another suit, or same suit one rank over).
/// </summary>
public sealed class CardTrick
{
    private const string Ranks = "JQK", Suits = "♠♥♣♦";
    private static readonly string[] Faces = [.. Suits.SelectMany(s => Ranks.Select(r => $"{r}{s}"))];

    private readonly Random _random;
    private readonly TimeProvider _time;
    private readonly Action _changed;
    private string[] _four = [];

    public CardTrick(Random random, TimeProvider time, Action changed)
    {
        (_random, _time, _changed) = (random, time, changed);
        Deal();
    }

    public string[] Cards { get; private set; } = [];
    public bool[] FaceUp { get; private set; } = [];
    public string Say { get; private set; } = "";
    public int Round { get; private set; }
    public bool Performing { get; private set; }
    public bool Revealed { get; private set; }
    public bool Gathered { get; private set; }
    public bool Shuffling { get; private set; }
    public int? Burning { get; private set; }

    public static bool NearMiss(string a, string b) =>
        a != b && (a[0] == b[0] || (a[1] == b[1] && Math.Abs(Ranks.IndexOf(a[0]) - Ranks.IndexOf(b[0])) == 1));

    public void Deal()
    {
        (var five, _four) = Pick();
        Cards = five;
        FaceUp = new bool[five.Length];
        Say = "memorise a card. don't forget it";
        (Revealed, Burning) = (false, null);
        Round++;
    }

    public void Flip(int card)
    {
        if (!Performing && !Revealed) FaceUp[card] = !FaceUp[card];
    }

    /// <summary>Nothing makes you turn the cards over first.</summary>
    public async Task Perform()
    {
        if (Performing || Revealed) return;
        Performing = true;
        Array.Clear(FaceUp);

        await Step(0, () => Say = "don't forget your card");
        await Step(1400, () => Gathered = true);
        await Step(500, () => (Say, Shuffling) = ("shuffling. hold on to your card", true));
        await Step(1400, () => Say = "still remember it?");
        await Step(1400, () => (Say, Shuffling, Gathered) = ("don't you dare forget it", false, false));
        await Step(1600, () => (Say, Burning) = ("seriously. remember your card", _random.Next(Cards.Length)));
        await Step(2100, () =>
        {
            Cards = _four;
            FaceUp = [.. _four.Select(_ => true)];
            Say = "look, we made your card disappear";
            (Burning, Performing, Revealed) = (null, false, true);
            Round++;
        });
    }

    private async Task Step(int afterMs, Action apply)
    {
        if (afterMs > 0) await Task.Delay(TimeSpan.FromMilliseconds(afterMs), _time);
        apply();
        _changed();
    }

    // Picks the five and their four stand-ins, dealing again if some card has no stand-in left.
    private (string[] Five, string[] Four) Pick()
    {
        while (true)
        {
            var five = Shuffled(Faces)[..5];
            var four = new List<string>();
            foreach (var card in Shuffled(five)[..4])
            {
                var other = Shuffled(Faces).FirstOrDefault(f => !five.Contains(f) && !four.Contains(f) && NearMiss(f, card));
                if (other is not null) four.Add(other);
            }
            if (four.Count == 4) return (five, Shuffled(four));
        }
    }

    private string[] Shuffled(IEnumerable<string> cards)
    {
        var a = cards.ToArray();
        _random.Shuffle(a);
        return a;
    }
}

/// <summary>
/// Impossible hangman. There is no secret word: every word that still fits stays in play, and each guess is answered in a
/// way that leaves no way to force a win. A letter is given out whenever that's safe, for hope.
/// </summary>
public sealed class Hangman
{
    public const int StartingLives = 3;

    private readonly Random _random;
    private string[] _words = [];
    private char[] _pattern = [];

    public Hangman(Random random)
    {
        _random = random;
        NewGame();
    }

    public int Lives { get; private set; }
    public HashSet<char> Guessed { get; } = [];
    /// <summary>The blanks, or the "answer" once you've lost.</summary>
    public string Shown { get; private set; } = "";
    public string? Result { get; private set; }
    public IReadOnlyList<string> Candidates => _words;

    public void NewGame()
    {
        _words = Words(_random.Next(2) == 0 ? 4 : 5);
        _pattern = [.. _words[0].Select(_ => '_')];
        Lives = StartingLives;
        Guessed.Clear();
        Result = null;
        Shown = new string(_pattern);
    }

    public void Guess(char letter)
    {
        if (Result is not null || !Guessed.Add(letter)) return;
        var (at, group, lives, _) = Split(_words, letter)
            .Select(g => (At: g.Key, Group: g.ToArray(), Left: g.Key == 0 ? Lives - 1 : Lives))
            .Select(o => (o.At, o.Group, o.Left, Winnable: o.Left > 0 && CanWin(o.Group, o.Left)))
            .OrderBy(o => o.Winnable).ThenBy(o => o.At == 0).ThenByDescending(o => o.Group.Length)
            .First();
        (_words, Lives) = (group, lives);
        for (var i = 0; i < _pattern.Length; i++)
            if ((at & (1 << i)) != 0) _pattern[i] = letter;

        var won = !_pattern.Contains('_');
        Shown = new string(_pattern);
        if (Lives > 0 && !won) return;
        // Only now is a word picked: any one that agrees with everything said so far.
        if (!won) Shown = _words[_random.Next(_words.Length)];
        Result = won ? "you win" : "you lose";
    }

    /// <summary>Could a perfect player still pin the word down from here without running out of lives?</summary>
    public static bool CanWin(string[] words, int lives)
    {
        if (words.Length == 1) return true;
        if (HasRhymes(words, lives + 1)) return false;
        var key = $"{lives}:{string.Join(',', words)}";
        if (Memo.TryGetValue(key, out var known)) return known;
        var result = false;
        for (var letter = 'a'; letter <= 'z' && !result; letter++)
        {
            var groups = Split(words, letter).ToArray();
            if (groups.Length == 1) continue;   // tells you nothing
            result = groups.All(g =>
            {
                var left = g.Key == 0 ? lives - 1 : lives;
                return left > 0 && CanWin([.. g], left);
            });
        }
        return Memo[key] = result;
    }

    private static readonly Dictionary<string, bool> Memo = [];

    // The shortcut that spares most of the search: words that differ in one letter only ("bill", "fill", "hill"…) can
    // be ruled out just one guess at a time, so with more of them than lives there's no way to force it. (A first
    // letter that also appears elsewhere in the word doesn't count: guessing it would give more away.)
    private static bool HasRhymes(string[] words, int count)
    {
        if (words.Length < count) return false;
        var seen = new Dictionary<(int, string), int>();
        foreach (var word in words)
            for (var at = 0; at < word.Length; at++)
            {
                if (word.IndexOf(word[at]) != word.LastIndexOf(word[at])) continue;
                var rest = (at, word.Remove(at, 1));
                seen[rest] = seen.GetValueOrDefault(rest) + 1;
                if (seen[rest] == count) return true;
            }
        return false;
    }

    // Groups the words by where the letter appears, as a bit per position (0 = nowhere).
    private static IEnumerable<IGrouping<int, string>> Split(string[] words, char letter) => words.GroupBy(w =>
    {
        var at = 0;
        for (var i = 0; i < w.Length; i++)
            if (w[i] == letter) at |= 1 << i;
        return at;
    });

    public static string[] Words(int length) =>
        [.. (length == 4 ? Four : Five).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length == length).Distinct()];

    // Word endings and the letters that start them: lots of near-identical words is what makes escape easy.
    private static string Family(params (string End, string Starts)[] families) =>
        string.Join(' ', families.SelectMany(f => f.Starts.Split(' ').Select(start => start + f.End)));

    private static readonly string Four = Family(
        ("ill", "b d f g h k m p r s t w"), ("all", "b c f h m t w"), ("ell", "b c d f s t w y"),
        ("ake", "b c f l m r t w"), ("ate", "d f g h l m r"), ("are", "b c d f h m r w"), ("ine", "d f l m n p v w"),
        ("one", "b c l t z"), ("ore", "b c m p s t w"), ("ack", "b h j l p r s t"), ("ick", "k l n p s t w"),
        ("ock", "d l m r s"), ("ump", "b d h j l p"), ("ent", "b d l r s t v w"), ("est", "b n p r t v w z"),
        ("ail", "b f h j m n p r s t"), ("ain", "g m p r v"), ("ear", "b d f g h n p r t w y"), ("ead", "b d h l r"),
        ("eat", "b h m n p s"), ("old", "b c f g h m s t"), ("ook", "b c h l n t"), ("ool", "c f p t w"),
        ("ank", "b r s t y"), ("ink", "l m p r s w"), ("ard", "b c h w y"), ("ark", "b d l m p"), ("and", "b h l s w"),
        ("ing", "k p r s w z"));

    private static readonly string Five = Family(
        ("atch", "b c h l m p w"), ("ight", "e f l m n r s t"), ("ound", "b f h m p r s w"), ("ower", "b c l m p t"),
        ("aste", "b c h p t w"), ("ouch", "c p t v"), ("ater", "c d h l w"), ("illy", "b d f h s"),
        ("ally", "b d r s t"), ("ough", "c r t"), ("aunt", "d h j t v"), ("ever", "f l n s"), ("ixed", "f m"),
        ("atty", "b c f p"), ("ummy", "d g m t y"), ("udge", "b f j n"), ("edge", "h l s w"), ("idge", "m r"))
        + " share scare spare stare snare shore snore spore swore chore shake snake stake shale stale scale whale"
        + " brake drake flake craze blaze brave crave grave shave slave stave trace brace grace space slice spice price"
        + " twice stick slick brick trick quick chick thick click flick prick stack slack black crack track quack snack"
        + " shack still skill spill chill drill grill frill trill quill swill small stall shall spell smell shell swell"
        + " dwell score store";
}

/// <summary>Your tapping speed is real. What "everyone else" does is made up, and moves away once you catch it.</summary>
public sealed class TapPace(Random random, TimeProvider time)
{
    private readonly Queue<DateTimeOffset> _recent = new();
    private DateTimeOffset? _since;
    private bool _jumped;

    public int Count { get; private set; }
    public double Average { get; private set; } = 3 + random.NextDouble();

    /// <summary>Taps a minute over the last minute. The first 30 seconds count as 30, so one tap isn't hundreds.</summary>
    public double Rate
    {
        get
        {
            var now = time.GetUtcNow();
            while (_recent.TryPeek(out var first) && now - first > TimeSpan.FromMinutes(1)) _recent.Dequeue();
            if (_since is not { } since) return 0;
            return _recent.Count * 60 / Math.Clamp((now - since).TotalSeconds, 30, 60);
        }
    }

    public string Nudge => Rate switch
    {
        < 15 => "tap, subtly",
        <= 30 => "you're blending in",
        <= 60 => "dude they're gonna know",
        _ => "they're all gonna know",
    };

    public void Tap()
    {
        var now = time.GetUtcNow();
        _since ??= now;
        _recent.Enqueue(now);
        Count++;
        if (Rate < Average) return;
        // You got there: first to 10–15, then 35% further every time.
        Average = _jumped ? Average * 1.35 : 10 + random.NextDouble() * 5;
        _jumped = true;
    }
}

/// <summary>All the mini games, and which one is open.</summary>
public sealed class NightGamesState
{
    public NightGamesState(Random? random = null, TimeProvider? time = null)
    {
        random ??= Random.Shared;
        time ??= TimeProvider.System;
        Cricket = new(random, time);
        Hands = new(random);
        Trick = new(random, time, () => Changed?.Invoke());
        Hangman = new(random);
        Pace = new(random, time);
    }

    /// <summary>Something moved without a tap (the card trick playing out).</summary>
    public event Action? Changed;

    public int Open { get; set; }
    public HandCricket Cricket { get; }
    public HandShapes Hands { get; }
    public CardTrick Trick { get; }
    public Hangman Hangman { get; }
    public TapPace Pace { get; }
}
