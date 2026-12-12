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
    /// <summary>Who beat whom, for the last throw ("rock beats lizard"); nothing on a tie.</summary>
    public string? Why { get; private set; }

    public void Throw(int hand)
    {
        var theirs = random.Next(All.Count);
        (Yours, Theirs) = (hand, theirs);
        Result = hand == theirs ? "tie" : All[hand].Beats.Contains(All[theirs].Name) ? "you win" : "you lose";
        Why = hand == theirs ? null : Result == "you win" ? $"{All[hand].Name} beats {All[theirs].Name}" : $"{All[theirs].Name} beats {All[hand].Name}";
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
    private CancellationTokenSource _stop = new();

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
        var stop = _stop.Token;
        try { await Show(stop); }
        catch (OperationCanceledException) { }
    }

    public void Interrupt()
    {
        if (!Performing) return;
        _stop.Cancel();
        _stop = new();
        (Performing, Gathered, Shuffling, Burning) = (false, false, false, null);
        Say = "memorise a card. don't forget it";
    }

    private async Task Show(CancellationToken stop)
    {
        Task Step(int afterMs, Action apply) => After(afterMs, apply, stop);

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

    private async Task After(int afterMs, Action apply, CancellationToken stop)
    {
        if (afterMs > 0) await Task.Delay(TimeSpan.FromMilliseconds(afterMs), _time, stop);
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

    private static readonly string[] Taunts =
    [
        "it was right there", "a child would have got that", "have you tried knowing words?",
        "I believed in you. briefly", "so close. no, not close", "my condolences to your vocabulary",
        "there were only 26 to choose from", "funny how that keeps happening",
    ];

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
    /// <summary>One remark, once you've lost.</summary>
    public string? Taunt { get; private set; }
    public IReadOnlyList<string> Candidates => _words;

    public void NewGame()
    {
        _words = Words(_random.Next(2) == 0 ? 4 : 5);
        _pattern = [.. _words[0].Select(_ => '_')];
        Lives = StartingLives;
        Guessed.Clear();
        Result = null;
        Taunt = null;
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
        if (!won) Taunt = Taunts[_random.Next(Taunts.Length)];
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

/// <summary>Almost every pat does nothing. Now and then, something.</summary>
public sealed class PetRock(Random random)
{
    public sealed record Event(string Say, string Move = "patted", string Face = "");

    public static readonly IReadOnlyList<Event> Events =
    [
        new("the rock hopped", "hop"),
        new("it wiggled. you saw that", "wiggle"),
        new("the rock rolled over", "roll"),
        new("the rock opened its eyes", Face: "••"),
        new("the rock is asleep", Face: "––"),
        new("purring (geologically)"),
        new("it would like you to stop. it would not like you to stop"),
    ];

    private int _quiet;
    private Event? _last;

    public int Pats { get; private set; }
    public Event? Now { get; private set; }
    /// <summary>A second, smaller rock has turned up. It stays.</summary>
    public bool Friend { get; private set; }

    public void Pat()
    {
        Pats++;
        // 1 in 100 on any pat, until there is one.
        if (!Friend && random.Next(100) == 99)
        {
            Friend = true;
            Now = new("i hope u don't mind i invited a friend");
            return;
        }
        // At least 8 quiet pats between happenings, then 1 in 15 on each.
        if (++_quiet <= 8 || random.Next(15) != 0)
        {
            Now = null;
            return;
        }
        _quiet = 0;
        var choices = Events.Where(e => e != _last).ToArray();
        Now = _last = choices[random.Next(choices.Length)];
    }
}

/// <summary>It asks you not to. The last plea leads back round to the first.</summary>
public sealed class TheButton
{
    public static readonly IReadOnlyList<string> Pleas =
    [
        "don't", "I said don't", "please", "that was the second please. implied", "you have a family", "it does nothing. so stop",
        "fine. it does something", "it did it. you missed it", "I'm telling everyone", "ok. we can be friends", "friends don't press",
        "who are you",
    ];

    private int _presses;

    public string Plea => Pleas[_presses % Pleas.Count];

    public void Press() => _presses++;
}

/// <summary>Hold your thumb down long enough for a prophecy. Letting go early gets you nothing.</summary>
public sealed class FortuneTeller(Random random, TimeProvider time, Action changed)
{
    // Any "when" has to read well in front of any "what".
    private static readonly string[] When =
    [
        "on a tuesday", "before lunch", "within the fortnight", "at 4:12", "during a long pause", "when you least expect soup",
        "by thursday, probably", "the moment you sit down", "halfway up the stairs", "at a stranger's wedding",
        "in a car park", "after the third biscuit", "at the next full moon", "while pretending to listen",
        "just as the kettle clicks", "some time in march", "in front of your in-laws", "mid-sneeze",
        "at 3am, for no reason", "on a video call, unmuted", "on the number 42 bus", "while holding too many things",
        "right after you say 'trust me'", "between two meetings",
    ];
    private static readonly string[] What =
    [
        "a goose will recognise you", "you will find one (1) sock", "a man called Derek will disagree",
        "your left shoe will know something", "you will wave back at someone who was not waving at you", "a spoon will let you down",
        "a pigeon will follow you with clear intent", "you will be made mayor of a very small roundabout",
        "a stranger will hand you a melon and leave", "your chair will make the noise and you will be blamed",
        "you will say 'you too' to a waiter", "a cheese will change your mind", "you will be the only one in costume",
        "an owl will raise concerns", "you will open the fridge and forget your own name", "your fitted sheet will win",
        "a child will ask what happened to your face", "you will push a pull door before a live audience",
        "a man with a ferret will offer sound advice", "you will inherit a canoe, with conditions",
        "autocorrect will cause a scandal", "you will be trapped in a talk about parking", "a duck will return what you lost",
        "you will laugh in a library and never recover", "your knees will announce your arrival",
        "a wizard will ask to borrow your charger", "you will find a crisp shaped like your enemy",
        "someone will describe you as 'fine'", "a jar will open for you and you alone",
        "a cat who dislikes you will choose your lap", "your dentist will remember everything",
        "you will step in something wet, wearing socks", "a goat will eat an important document",
        "you will clap first and clap alone", "your good dish will never be returned", "you will be asked to help move a piano",
        "a seagull will take your chips and your confidence", "the perfect comeback will arrive, eleven years late",
        "your houseplant will forgive you", "a fax will arrive. do not read it", "you will be mistaken for a Kevin, to great success",
        "the printer will sense your fear", "a moth will take a personal interest", "you will call your boss 'mum'",
        "a distant aunt will post you a ham", "your shadow will take a day off", "you will discover a third sock drawer",
        "a spider you trusted will move into the bedroom", "you will win a raffle and regret the prize",
        "a vending machine will give you two, then judge you", "you will hold a door for someone much too far away",
        "your pillow will have no cool side", "a swan will bring up what you did", "you will attend a party by mistake and thrive",
        "a baby will find you deeply suspicious", "the trolley with the bad wheel will find you",
        "you will be right and nobody will be there", "a llama will share your opinion",
        "you will send a voice note that is mostly wind", "a neighbour will want to discuss bins",
        "you will sneeze eleven times and lose all respect", "it will be carrot cake", "a squirrel will bury something of yours",
    ];

    private int _hold;

    public bool Reading { get; private set; }
    public string Says { get; private set; } = "hold your thumb here to learn your fate";

    public async Task Press()
    {
        var hold = ++_hold;
        (Reading, Says) = (true, "reading your thumb");
        await Task.Delay(TimeSpan.FromMilliseconds(1500), time);
        if (hold != _hold || !Reading) return;
        (Reading, Says) = (false, $"{When[random.Next(When.Length)]}, {What[random.Next(What.Length)]}");
        changed();
    }

    public void Release()
    {
        if (!Reading) return;
        _hold++;
        (Reading, Says) = (false, "the spirits require more thumb");
    }
}

/// <summary>Your stamp is accepted, and judged. No answer is right.</summary>
public sealed class Customs
{
    private static readonly string[] Travellers =
    [
        "a damp wizard", "three ducks in one coat", "a man declaring nothing, loudly", "your own cousin, allegedly",
        "a ghost with a visa", "a baker carrying one suspicious loaf", "someone who is mostly hat", "a retired pirate, 4 years old",
    ];
    private static readonly string[] Admitted = ["bold", "on your head be it", "my mother would have said no", "lovely. terrible, but lovely"];
    private static readonly string[] Refused = ["cold", "they had a nice face", "finally, some standards", "you will hear from their hat"];

    private readonly Random _random;
    private int _stamped;

    public Customs(Random random)
    {
        _random = random;
        Traveller = Travellers[random.Next(Travellers.Length)];
    }

    public string Traveller { get; private set; }
    public string Officer { get; private set; } = "papers.";

    public void Stamp(bool admit)
    {
        var opinions = admit ? Admitted : Refused;
        Officer = ++_stamped % 10 == 0 ? "I am going on my break. (he does not)" : opinions[_random.Next(opinions.Length)];
        var next = Travellers.Where(t => t != Traveller).ToArray();
        Traveller = next[_random.Next(next.Length)];
    }
}

/// <summary>Count sheep. Now and then it is not a sheep: tapping that counts nothing, and it leaves.</summary>
public sealed class SheepCount(Random random)
{
    public sealed record Intruder(string Icon, string Says);

    private static readonly Intruder[] NotSheep = [new("🐐", "that is a goat"), new("🐺", "do not count that"), new("🦙", "nice try"), new("🪑", "chair")];

    public int Count { get; private set; }
    public Intruder? Other { get; private set; }
    public string Says { get; private set; } = "count them";

    public void Tap()
    {
        if (Other is not null)
        {
            (Says, Other) = (Other.Says, null);
            return;
        }
        Count++;
        Says = "";
        if (random.Next(12) == 0) Other = NotSheep[random.Next(NotSheep.Length)];
    }
}

/// <summary>Stop the clock at 10.00. It shows for 3 seconds, then you're on your own.</summary>
public sealed class StopAtTen(TimeProvider time, Action changed)
{
    private long _from;
    private int _run;

    public bool Running { get; private set; }
    public double? Stopped { get; private set; }
    public string Says { get; private set; } = "stop it at 10.00";

    private double Elapsed => time.GetElapsedTime(_from).TotalSeconds;

    public string Clock =>
        Running ? Elapsed < 3 ? Seconds(Elapsed) : "?.??"
        : Seconds(Stopped ?? 0);

    private static string Seconds(double s) => s.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    public void Interrupt()
    {
        if (!Running) return;
        _run++;
        (Running, Stopped, Says) = (false, null, "stop it at 10.00");
    }

    public async Task Press()
    {
        if (Running)
        {
            var seconds = Elapsed;
            var off = Math.Abs(seconds - 10);
            (Running, Stopped) = (false, seconds);
            Says = off < 0.005 ? "witchcraft" : off < 0.25 ? "annoyingly good" : off < 1 ? "close" : "were you asleep?";
            return;
        }
        var run = ++_run;
        (_from, Running, Says) = (time.GetTimestamp(), true, "");
        // Redraw only while the clock is showing.
        while (Running && run == _run && Elapsed < 3)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), time);
            changed();
        }
    }
}

/// <summary>Draw a circle in one stroke: scored on how round it is, and on going all the way round.</summary>
public sealed class CircleTrace
{
    private readonly List<(double X, double Y)> _points = [];
    private bool _drawing;

    public IReadOnlyList<(double X, double Y)> Points => _points;
    public string Says { get; private set; } = "draw a circle. one go, no lifting";

    public void Down(double x, double y)
    {
        _points.Clear();
        _points.Add((x, y));
        (_drawing, Says) = (true, "");
    }

    public void Move(double x, double y)
    {
        if (_drawing) _points.Add((x, y));
    }

    public void Interrupt()
    {
        if (!_drawing) return;
        _drawing = false;
        _points.Clear();
        Says = "draw a circle. one go, no lifting";
    }

    public void Up()
    {
        if (!_drawing) return;
        _drawing = false;
        Says = Score(_points) is not { } score ? "that is not a circle. that is a gesture"
            : $"{score}% round. {(score > 90 ? "suspicious" : score > 70 ? "respectable" : score > 40 ? "a potato, but a nice one" : "who hurt you")}";
    }

    public static int? Score(IReadOnlyList<(double X, double Y)> points)
    {
        if (points.Count < 12) return null;
        var cx = (points.Min(p => p.X) + points.Max(p => p.X)) / 2;
        var cy = (points.Min(p => p.Y) + points.Max(p => p.Y)) / 2;
        var radii = points.Select(p => Math.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy))).ToArray();
        var mean = radii.Average();
        if (mean < 20) return null;
        var spread = Math.Sqrt(radii.Average(r => (r - mean) * (r - mean))) / mean;
        var turned = 0.0;
        for (var i = 1; i < points.Count; i++)
        {
            var d = Math.Atan2(points[i].Y - cy, points[i].X - cx) - Math.Atan2(points[i - 1].Y - cy, points[i - 1].X - cx);
            if (d > Math.PI) d -= 2 * Math.PI;
            if (d < -Math.PI) d += 2 * Math.PI;
            turned += d;
        }
        return (int)Math.Round(Math.Max(0, 1 - spread * 5) * Math.Min(1, Math.Abs(turned) / (2 * Math.PI)) * 100);
    }
}

/// <summary>25 copies of one letter, one of them tilted. The tilt shrinks as you go.</summary>
public sealed class OddOneOut
{
    private static readonly string[] Glyphs = ["R", "F", "7", "k", "4"];
    private readonly Random _random;

    public OddOneOut(Random random)
    {
        _random = random;
        Plant();
    }

    public int Found { get; private set; }
    public string Glyph { get; private set; } = "";
    public int Odd { get; private set; }
    public int Tilt => Math.Max(8, 30 - Found * 2);
    public string Says { get; private set; } = "one of these is not like the others";

    public void Pick(int cell)
    {
        if (cell != Odd)
        {
            Says = "that one is perfectly normal. apologise";
            return;
        }
        Found++;
        Says = "";
        Plant();
    }

    private void Plant() => (Glyph, Odd) = (Glyphs[_random.Next(Glyphs.Length)], _random.Next(25));
}

/// <summary>Is the next number, 1 to 100, higher or lower? It is never the same one again.</summary>
public sealed class HigherLower
{
    private readonly Random _random;

    public HigherLower(Random random)
    {
        _random = random;
        Number = random.Next(1, 101);
    }

    public int Number { get; private set; }
    public int Streak { get; private set; }
    public int Best { get; private set; }
    public string Says { get; private set; } = "1 to 100. what comes next?";

    public void Guess(bool higher)
    {
        // One of the other 99.
        var next = _random.Next(1, 100);
        if (next >= Number) next++;
        var right = next > Number == higher;
        Number = next;
        Streak = right ? Streak + 1 : 0;
        Best = Math.Max(Best, Streak);
        Says = right ? "yes" : "no";
    }
}

/// <summary>Watch, then copy. No sound; the sequence grows by one each round.</summary>
public sealed class Simon(Random random, TimeProvider time, Action changed)
{
    private readonly List<int> _sequence = [];
    private int _at;
    private int _flash;
    private CancellationTokenSource _stop = new();

    public IReadOnlyList<int> Sequence => _sequence;
    public int? Lit { get; private set; }
    public bool Playing { get; private set; }
    public bool Listening { get; private set; }
    public string Says { get; private set; } = "watch, then copy";

    public Task Start()
    {
        if (Playing) return Task.CompletedTask;
        _sequence.Clear();
        Playing = true;
        return Round();
    }

    public Task Press(int pad)
    {
        if (!Listening) return Task.CompletedTask;
        _ = Flash(pad);
        if (pad != _sequence[_at])
        {
            (Listening, Playing, Says) = (false, false, $"no. you managed {_sequence.Count - 1}");
            return Task.CompletedTask;
        }
        return ++_at == _sequence.Count ? Round() : Task.CompletedTask;
    }

    /// <summary>The pad you touched lights up for a moment, right or wrong. A quick second touch keeps its own light.</summary>
    private async Task Flash(int pad)
    {
        Lit = pad;
        changed();
        var mine = ++_flash;
        await Wait(220);
        if (_flash != mine) return;
        Lit = null;
        changed();
    }

    public void Interrupt()
    {
        if (!Playing) return;
        _stop.Cancel();
        _stop = new();
        (Playing, Listening, Lit, Says) = (false, false, null, "watch, then copy");
    }

    private async Task Round()
    {
        var stop = _stop.Token;
        try { await Pattern(stop); }
        catch (OperationCanceledException) { }
    }

    private async Task Pattern(CancellationToken stop)
    {
        Task Pause(int ms) => Task.Delay(TimeSpan.FromMilliseconds(ms), time, stop);
        (Listening, _at, Says) = (false, 0, "watch");
        _sequence.Add(random.Next(4));
        await Pause(600);
        foreach (var pad in _sequence)
        {
            Lit = pad;
            changed();
            await Pause(350);
            Lit = null;
            changed();
            await Pause(200);
        }
        (Listening, Says) = (true, "your turn");
        changed();
    }

    private Task Wait(int ms) => Task.Delay(TimeSpan.FromMilliseconds(ms), time);
}

/// <summary>Nim with one row of flags: take one, two or three, and whoever takes the last one wins. You go first, so
/// it can be beaten; the phone plays perfectly whenever it gets the chance.</summary>
public sealed class Nim(Random random)
{
    public const int Start = 21;
    private const string Rules = "take 1, 2 or 3. last flag wins";

    private static readonly string[] Smug = ["predictable", "interesting choice", "are you sure", "I have seen how this ends"];

    public int Left { get; private set; } = Start;
    public string Says { get; private set; } = Rules;
    public bool Over => Left == 0;
    public int Wins { get; private set; }
    public int Losses { get; private set; }

    public void Take(int flags)
    {
        if (flags < 1 || flags > 3 || flags > Left) return;
        Left -= flags;
        if (Left == 0)
        {
            Wins++;
            Says = "you win. I allowed it";
            return;
        }
        // Leaving a multiple of four wins. When it can't, it takes anything and hopes.
        var mine = Left % 4 != 0 ? Left % 4 : random.Next(1, 4);
        Left -= mine;
        if (Left == 0)
        {
            Losses++;
            Says = $"I took {mine}. the last one. obviously";
            return;
        }
        Says = $"I took {mine}. {(Left % 4 == 0 ? Smug[random.Next(Smug.Length)] : "hm.")}";
    }

    public void NewGame() => (Left, Says) = (Start, Rules);
}

/// <summary>A sheet of bubbles. Now and then one refuses the first time, or sighs as it goes.</summary>
public sealed class BubbleWrap(Random random)
{
    public const int Size = 24;

    private static readonly string[] Refusals = ["no", "not that one", "it would rather not", "this bubble has plans"];
    private static readonly string[] Sighs = ["it sighed", "*sigh*", "that one had plans for thursday", "it went quietly. too quietly"];

    private readonly bool[] _popped = new bool[Size];
    private readonly bool[] _refused = new bool[Size];

    public string Says { get; private set; } = "go on";
    public bool Popped(int bubble) => _popped[bubble];
    public bool Refused(int bubble) => _refused[bubble] && !_popped[bubble];
    public bool Done => _popped.All(p => p);

    public void Pop(int bubble)
    {
        if (_popped[bubble]) return;
        if (!_refused[bubble] && random.Next(12) == 3)
        {
            _refused[bubble] = true;
            Says = Refusals[random.Next(Refusals.Length)];
            return;
        }
        _popped[bubble] = true;
        Says = random.Next(8) == 3 ? Sighs[random.Next(Sighs.Length)] : "pop";
        if (Done) Says = "all gone. was it worth it";
    }

    public void NewSheet()
    {
        Array.Clear(_popped);
        Array.Clear(_refused);
        Says = "go on";
    }
}

/// <summary>It stares for five to ten seconds, then gives up and pays you a compliment.</summary>
public sealed class StaringContest(Random random, TimeProvider time, Action changed)
{
    private int _round;

    public bool Staring { get; private set; }
    public string Says { get; private set; } = "a staring contest";

    public async Task Start()
    {
        if (Staring) return;
        var round = ++_round;
        (Staring, Says) = (true, "...");
        await Task.Delay(TimeSpan.FromMilliseconds(random.Next(5000, 10001)), time);
        if (round != _round) return;
        (Staring, Says) = (false, "you have pretty eyes");
        changed();
    }

    public void Interrupt()
    {
        if (!Staring) return;
        _round++;
        (Staring, Says) = (false, "a staring contest");
    }
}

/// <summary>One clause after another. The only button is accept.</summary>
public sealed class Terms
{
    public static readonly IReadOnlyList<string> Clauses =
    [
        "you agree to be perceived", "you will not look directly at the moon", "all snacks brought to this game are communal",
        "the phone may, at its discretion, be tired", "you waive the right to say 'I was asleep'",
        "if a goose asks, you never saw us", "we may collect your vibes. we will not give them back",
        "in the event of wolves, remain seated", "you accept that soup is not a drink", "you agree to act surprised",
        "'just a feeling' is not admissible", "you will not sue the pet rock, or its friends",
        "clauses may be added while you are not looking", "you have read these terms. we both know you have not",
        "you consent to one (1) mysterious noise a night", "should you win, you must be normal about it",
        "your spare socks now belong to the dryer", "a man called Derek may review your choices",
        "you agree that you agreed", "these terms have changed. please accept them again",
    ];

    private int _accepted;

    public int Number => _accepted + 1;
    public string Clause => Clauses[_accepted % Clauses.Count];
    public void Accept() => _accepted++;
}

/// <summary>All the mini games, and which one is open.</summary>
public sealed class NightGamesState
{
    public NightGamesState(Random? random = null, TimeProvider? time = null)
    {
        random ??= System.Random.Shared;
        _dice = random;
        time ??= TimeProvider.System;
        Cricket = new(random, time);
        Hands = new(random);
        Trick = new(random, time, () => Changed?.Invoke());
        Hangman = new(random);
        Pace = new(random, time);
        Rock = new(random);
        Button = new();
        Fortune = new(random, time, () => Changed?.Invoke());
        Customs = new(random);
        Sheep = new(random);
        Ten = new(time, () => Changed?.Invoke());
        Circle = new();
        Odd = new(random);
        HigherLower = new(random);
        Simon = new(random, time, () => Changed?.Invoke());
        Nim = new(random);
        Bubbles = new(random);
        Stare = new(random, time, () => Changed?.Invoke());
        Terms = new();
    }

    public const int Count = 19;

    /// <summary>What the menu calls each game, in the same order as <see cref="Open"/>.</summary>
    public static readonly IReadOnlyList<string> Names =
    [
        "Hand cricket", "RPSLS", "Card trick", "Hangman", "Tap counter", "Pet rock", "The button", "Fortune teller",
        "Customs", "Sheep", "Stop at 10.00", "Circle", "Odd one out", "Higher or lower", "Simon",
        "Nim", "Bubble wrap", "Staring contest", "Terms and conditions",
    ];

    private readonly HashSet<int> _pool = [];
    private readonly Random _dice;

    /// <summary>The games ticked in the menu. Random and ‹ › stay inside them; with none ticked, every game is in.</summary>
    public IReadOnlyCollection<int> Pool => _pool;
    public bool InPool(int game) => _pool.Contains(game);
    public void Toggle(int game) { if (!_pool.Remove(game)) _pool.Add(game); }
    private bool Allowed(int game) => _pool.Count == 0 || _pool.Contains(game);

    /// <summary>A game from the pool other than the one open (unless it's the only one).</summary>
    public int Random()
    {
        var options = Enumerable.Range(0, Count).Where(g => Allowed(g) && g != Open).ToList();
        return options.Count == 0 ? Open : options[_dice.Next(options.Count)];
    }

    /// <summary>The next game in the pool going forwards (+1) or back (-1), wrapping round.</summary>
    public int Step(int direction)
    {
        for (var i = 1; i <= Count; i++)
        {
            var game = ((Open + direction * i) % Count + Count) % Count;
            if (Allowed(game)) return game;
        }
        return Open;
    }

    /// <summary>Something moved without a tap (the card trick playing out).</summary>
    public event Action? Changed;

    public int Open { get; set; }
    public HandCricket Cricket { get; }
    public HandShapes Hands { get; }
    public CardTrick Trick { get; }
    public Hangman Hangman { get; }
    public TapPace Pace { get; }
    public PetRock Rock { get; }
    public TheButton Button { get; }
    public FortuneTeller Fortune { get; }
    public Customs Customs { get; }
    public SheepCount Sheep { get; }
    public StopAtTen Ten { get; }
    public CircleTrace Circle { get; }
    public OddOneOut Odd { get; }
    public HigherLower HigherLower { get; }
    public Simon Simon { get; }
    public Nim Nim { get; }
    public BubbleWrap Bubbles { get; }
    public StaringContest Stare { get; }
    public Terms Terms { get; }
    private int _night = -1;

    /// <summary>A new night starts you on a random game.</summary>
    public void StartNight(int night)
    {
        if (night == _night) return;
        (_night, Open, Picking) = (night, Random(), false);
    }

    /// <summary>You've been called away: anything running against the clock stops, ready to start again.</summary>
    public void Interrupt()
    {
        Trick.Interrupt();
        Fortune.Release();
        Ten.Interrupt();
        Circle.Interrupt();
        Simon.Interrupt();
        Stare.Interrupt();
    }

    /// <summary>The list of games is showing instead of the open one.</summary>
    public bool Picking { get; set; }
}
