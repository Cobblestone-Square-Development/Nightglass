using Bunit;
using Microsoft.Extensions.Time.Testing;
using Nightglass.Web.Services;
using static Nightglass.Engine.RoleId;

namespace Nightglass.Web.Tests;

/// <summary>The mini games a phone shows when it isn't up at night.</summary>
public class NightGamesTests
{
    /// <summary>Rolls whatever the test says next.</summary>
    private sealed class Loaded : Random
    {
        public int Roll { get; set; }
        public override int Next(int maxValue) => Roll;
        public override int Next(int minValue, int maxValue) => Roll;
        public override double NextDouble() => 0.5;
    }

    [Fact]
    public void A_phone_that_is_not_up_gets_the_games_and_their_taps_stay_on_it()
    {
        using var t = new Table(1, Werewolf, Villager, Werewolf, Seer, Villager, Villager);
        t.Start();
        var cut = t.Render();

        cut.FindAll("button.ng-spot")[3].Click();
        Assert.Contains("turn:", cut.Find(".ng-mid").TextContent);
        for (var tab = 1; tab < 5; tab++)
        {
            cut.FindAll(".ng-tabs button")[tab].Click();
            Assert.NotNull(cut.Find(".night-games"));
        }
        cut.Find(".ng-pad").Click();
        Assert.Empty(t.Client.Calls);
    }

    [Fact]
    public void The_games_make_way_for_your_turn()
    {
        using var t = new Table(0, Werewolf, Villager, Werewolf, Seer, Villager, Villager);
        t.Start();
        Assert.Empty(t.Render().FindAll(".night-games"));
    }

    [Fact]
    public void Hand_cricket_is_one_wicket_each_and_they_chase()
    {
        var dice = new Loaded();
        var time = new FakeTimeProvider();
        var game = new HandCricket(dice, time);
        void Ball(int yours, int theirs) { dice.Roll = theirs; game.Play(yours); }

        Ball(4, 2);
        Ball(3, 3);                      // you're out for 4
        Assert.Equal((false, 0, 5), (game.YourInnings, game.Score, game.Target));
        Ball(1, 4);
        Assert.False(game.Over);         // level
        Ball(1, 2);
        Assert.Equal("you lose", game.Result);
        Ball(5, 1);
        Assert.Equal("you lose", game.Result);   // too soon to start again

        time.Advance(TimeSpan.FromSeconds(2));
        Ball(5, 1);
        Ball(2, 2);
        Ball(6, 6);
        Assert.Equal("you win", game.Result);

        time.Advance(TimeSpan.FromSeconds(2));
        Ball(3, 3);
        Ball(4, 4);
        Assert.Equal("tie", game.Result);
    }

    [Fact]
    public void Every_hand_beats_two_others()
    {
        var dice = new Loaded();
        var game = new HandShapes(dice);
        for (var you = 0; you < 5; you++)
            for (var them = 0; them < 5; them++)
            {
                dice.Roll = them;
                game.Throw(you);
                Assert.Equal(you == them, game.Result == "tie");
            }
        Assert.Equal((10, 10), (game.Wins, game.Losses));
    }

    [Fact]
    public void The_card_trick_swaps_every_card_for_a_near_miss()
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var time = new FakeTimeProvider();
            var trick = new CardTrick(new Random(seed), time, () => { });
            var five = trick.Cards;

            var playing = trick.Perform();   // without turning a single card over
            for (var i = 0; i < 100 && !playing.IsCompleted; i++) time.Advance(TimeSpan.FromMilliseconds(500));

            Assert.True(trick.Revealed);
            Assert.Equal(4, trick.Cards.Distinct().Count());
            Assert.All(trick.Cards, card => Assert.DoesNotContain(card, five));
            Assert.All(trick.Cards, card => Assert.Contains(five, was => CardTrick.NearMiss(card, was)));
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void Hangman_cannot_be_forced(int length) =>
        Assert.False(Hangman.CanWin(Hangman.Words(length), Hangman.StartingLives));

    // The same question answered the slow way, with no shortcuts, to check the quick one against.
    private static bool Exhaustive(string[] words, int lives) =>
        words.Length == 1 || "abcdefghijklmnopqrstuvwxyz".Any(letter =>
        {
            var groups = words.GroupBy(w => string.Concat(w.Select(c => c == letter ? '1' : '0'))).ToArray();
            return groups.Length > 1 && groups.All(g =>
            {
                var left = g.Key.Contains('1') ? lives : lives - 1;
                return left > 0 && Exhaustive([.. g], left);
            });
        });

    [Fact]
    public void Hangman_shortcut_agrees_with_an_exhaustive_search()
    {
        var random = new Random(1);
        var answers = new HashSet<bool>();
        for (var i = 0; i < 1500; i++)
        {
            var all = Hangman.Words(i % 2 == 0 ? 4 : 5);
            // A window of neighbours, so there are plenty of rhymes among them.
            var words = all.Skip(random.Next(all.Length - 12)).Take(12).Where(_ => random.Next(3) > 0).ToArray();
            if (words.Length == 0) continue;
            var lives = 1 + random.Next(3);
            var expected = Exhaustive(words, lives);
            Assert.True(expected == Hangman.CanWin(words, lives), $"{lives}: {string.Join(' ', words)}");
            answers.Add(expected);
        }
        Assert.Equal(2, answers.Count);
    }

    [Fact]
    public void Hangman_gives_hope_but_never_the_game_and_never_contradicts_itself()
    {
        var hopeful = 0;
        for (var seed = 0; seed < 200; seed++)
        {
            var random = new Random(seed);
            var game = new Hangman(random);
            var letters = "abcdefghijklmnopqrstuvwxyz".ToCharArray();
            random.Shuffle(letters);
            var blanks = game.Shown;
            foreach (var letter in letters)
            {
                if (game.Result is not null) break;
                game.Guess(letter);
                if (game.Result is null) blanks = game.Shown;
            }
            Assert.Equal("you lose", game.Result);
            Assert.Contains(game.Shown, game.Candidates);
            // The "answer" has each guessed letter exactly where it was shown, and nowhere else.
            for (var i = 0; i < game.Shown.Length; i++)
                if (blanks[i] != '_') Assert.Equal(blanks[i], game.Shown[i]);
            if (blanks.Any(c => c != '_')) hopeful++;
        }
        Assert.True(hopeful > 150, $"Only {hopeful} games showed a letter.");
    }

    [Fact]
    public void The_average_moves_away_as_you_catch_it()
    {
        var time = new FakeTimeProvider();
        var pace = new TapPace(new Loaded(), time);
        Assert.Equal(3.5, pace.Average);
        pace.Tap();
        Assert.Equal(3.5, pace.Average);
        time.Advance(TimeSpan.FromSeconds(1));
        pace.Tap();
        Assert.Equal(12.5, pace.Average);

        for (var i = 0; i < 6; i++) { time.Advance(TimeSpan.FromSeconds(1)); pace.Tap(); }
        Assert.Equal(12.5 * 1.35, pace.Average, 6);
        Assert.Equal("you're blending in", pace.Nudge);

        time.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(0, pace.Rate);
    }
}
