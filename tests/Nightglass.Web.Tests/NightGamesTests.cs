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

        cut.Find(".ng-which").Click();
        cut.FindAll(".ng-menu .ng-name")[0].Click();
        cut.FindAll("button.ng-spot")[3].Click();
        Assert.Contains("turn:", cut.Find(".ng-mid").TextContent);
        for (var game = 1; game < NightGamesState.Count; game++)
        {
            cut.Find("[aria-label='next game']").Click();
            Assert.NotNull(cut.Find(".ng-ring, .ng-box"));
            Assert.Equal(NightGamesState.Names[game], cut.Find(".ng-title").TextContent);
        }
        cut.Find(".ng-which").Click();
        Assert.Equal(NightGamesState.Count, cut.FindAll(".ng-menu .ng-name").Count);
        cut.FindAll(".ng-menu .ng-name")[4].Click();
        cut.Find(".ng-pad").Click();
        Assert.Empty(t.Client.Calls);
    }

    [Fact]
    public void Random_and_the_arrows_stay_inside_the_ticked_games()
    {
        var games = new NightGamesState(new Loaded());
        Assert.Equal(1, games.Random());   // nothing ticked: any game but this one
        games.Toggle(2);
        games.Toggle(9);
        Assert.Equal(new[] { 2, 9 }, games.Pool.Order());
        Assert.Equal(2, games.Step(1));
        games.Open = 2;
        Assert.Equal(9, games.Step(1));
        Assert.Equal(9, games.Step(-1));
        Assert.Equal(9, games.Random());
        games.Toggle(2);
        games.Toggle(9);
        Assert.Empty(games.Pool);
        Assert.Equal(3, games.Step(1));
    }

    [Fact]
    public void You_start_on_a_random_game_and_the_dice_button_rolls_another()
    {
        using var t = new Table(1, Werewolf, Villager, Werewolf, Seer, Villager, Villager);
        t.Start();
        var cut = t.Render();

        cut.Find(".ng-which").Click();
        cut.FindAll(".ng-tick")[7].Click();      // shortlist of one: Fortune teller
        cut.FindAll(".ng-tick")[8].Click();      // and Customs
        string Shown() => cut.Find(".ng-which").TextContent.Trim();
        cut.Find(".ng-roll").Click();
        var first = Shown();
        Assert.Contains(first, new[] { "8 / 19", "9 / 19" });
        cut.Find(".ng-roll").Click();
        Assert.NotEqual(first, Shown());
    }

    [Fact]
    public void Your_turn_is_announced_over_your_game_and_you_come_back_to_it()
    {
        using var t = new Table(1, Werewolf, Henchman, Werewolf, Villager, Seer, Villager);
        t.Start();
        var cut = t.Render();
        string Shown() => cut.Find(".ng-title").TextContent;
        var game = Shown();                                   // not up yet: playing

        t.SkipTo(Henchman);
        cut.WaitForAssertion(() => Assert.Contains("your turn", cut.Find(".turn-banner").TextContent));
        Assert.Empty(cut.FindAll(".turn-panel"));             // the game is still there, under the banner
        Assert.NotEmpty(cut.FindAll(".night-games"));

        t.Advance(1.1);
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".turn-panel")));
        Assert.True(cut.Find(".turn-panel").HasAttribute("inert"));
        t.Advance(0.5);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".night-games")));
        Assert.False(cut.Find(".turn-panel").HasAttribute("inert"));

        t.SkipTo(Seer);                                       // your turn passes
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".night-games")));
        Assert.Equal(game, Shown());
        t.Advance(0.6);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".turn-panel")));
    }

    [Fact]
    public void Being_called_away_stops_the_timed_games()
    {
        var time = new FakeTimeProvider();
        var games = new NightGamesState(new Random(1), time);
        _ = games.Trick.Perform();
        _ = games.Ten.Press();
        _ = games.Simon.Start();
        _ = games.Stare.Start();
        games.Interrupt();
        Run(time, 15000);
        Assert.Equal((false, false, false, false),
            (games.Trick.Performing, games.Ten.Running, games.Simon.Playing, games.Stare.Staring));
        Assert.False(games.Trick.Revealed);
        Assert.Equal("a staring contest", games.Stare.Says);
    }

    [Fact]
    public void The_menu_ticks_games_and_plays_one()
    {
        using var t = new Table(1, Werewolf, Villager, Werewolf, Seer, Villager, Villager);
        t.Start();
        var cut = t.Render();

        cut.Find(".ng-which").Click();
        cut.FindAll(".ng-tick")[5].Click();
        Assert.Equal("true", cut.FindAll(".ng-tick")[5].GetAttribute("aria-checked"));
        Assert.Contains("random of 1", cut.Find(".ng-box .ng-pill").TextContent);
        cut.Find(".ng-box .ng-pill").Click();
        Assert.Empty(cut.FindAll(".ng-menu"));
        Assert.Equal("6 / 19", cut.Find(".ng-which").TextContent.Trim());

        cut.Find(".ng-title").Click();                    // the name card opens the menu too
        Assert.Equal(NightGamesState.Count, cut.FindAll(".ng-menu .ng-name").Count);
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
    public void Hands_say_who_beat_whom()
    {
        var dice = new Loaded();
        var game = new HandShapes(dice);
        Assert.Null(game.Why);
        dice.Roll = 3;                       // lizard
        game.Throw(0);                       // rock
        Assert.Equal(("you win", "rock beats lizard"), (game.Result, game.Why));
        dice.Roll = 1;                       // paper
        game.Throw(0);
        Assert.Equal(("you lose", "paper beats rock"), (game.Result, game.Why));
        game.Throw(1);
        Assert.Equal(("tie", null), (game.Result, game.Why));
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
            Assert.NotNull(game.Taunt);
            Assert.Contains(game.Shown, game.Candidates);
            // The "answer" has each guessed letter exactly where it was shown, and nowhere else.
            for (var i = 0; i < game.Shown.Length; i++)
                if (blanks[i] != '_') Assert.Equal(blanks[i], game.Shown[i]);
            if (blanks.Any(c => c != '_')) hopeful++;
            game.NewGame();
            Assert.Null(game.Taunt);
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

    private static void Run(FakeTimeProvider time, int ms)
    {
        for (var i = 0; i < ms / 50; i++) time.Advance(TimeSpan.FromMilliseconds(50));
    }

    [Fact]
    public void The_rock_stays_quiet_for_at_least_eight_pats()
    {
        var rock = new PetRock(new Loaded());   // always rolls the lucky number
        for (var i = 0; i < 8; i++) { rock.Pat(); Assert.Null(rock.Now); }
        rock.Pat();
        Assert.NotNull(rock.Now);
        rock.Pat();
        Assert.Null(rock.Now);
    }

    [Fact]
    public void The_rock_invites_a_friend_once_and_the_friend_stays()
    {
        var dice = new Loaded { Roll = 99 };
        var rock = new PetRock(dice);
        rock.Pat();
        Assert.Equal((true, "i hope u don't mind i invited a friend"), (rock.Friend, rock.Now?.Say));
        dice.Roll = 1;
        rock.Pat();
        Assert.Equal((true, (PetRock.Event?)null), (rock.Friend, rock.Now));
    }

    [Fact]
    public void Nim_can_be_beaten_by_leaving_fours()
    {
        var nim = new Nim(new Loaded { Roll = 3 });
        nim.Take(1);                                  // 20 left, so whatever it takes can be made up to four
        while (!nim.Over) nim.Take(nim.Left % 4);
        Assert.Equal((1, 0, "you win. I allowed it"), (nim.Wins, nim.Losses, nim.Says));
    }

    [Fact]
    public void Nim_punishes_a_slip()
    {
        var nim = new Nim(new Loaded { Roll = 1 });
        nim.Take(3);                                  // 18 left: it takes 2 and has you
        Assert.Equal(16, nim.Left);
        while (!nim.Over) nim.Take(1);
        Assert.Equal((0, 1), (nim.Wins, nim.Losses));
        nim.NewGame();
        Assert.Equal((Nim.Start, false), (nim.Left, nim.Over));
    }

    [Fact]
    public void A_stubborn_bubble_takes_two_goes()
    {
        var dice = new Loaded { Roll = 3 };           // the roll that makes a bubble refuse
        var wrap = new BubbleWrap(dice);
        wrap.Pop(0);
        Assert.Equal((false, true), (wrap.Popped(0), wrap.Refused(0)));
        wrap.Pop(0);
        Assert.Equal((true, false), (wrap.Popped(0), wrap.Refused(0)));

        dice.Roll = 0;
        for (var i = 1; i < BubbleWrap.Size; i++) wrap.Pop(i);
        Assert.Equal((true, "all gone. was it worth it"), (wrap.Done, wrap.Says));
        wrap.NewSheet();
        Assert.Equal((false, false), (wrap.Done, wrap.Popped(0)));
    }

    [Fact]
    public void The_stare_gives_up_and_compliments_you()
    {
        var time = new FakeTimeProvider();
        var stare = new StaringContest(new Loaded { Roll = 7000 }, time, () => { });
        _ = stare.Start();
        Run(time, 6900);
        Assert.True(stare.Staring);
        Run(time, 200);
        Assert.Equal((false, "you have pretty eyes"), (stare.Staring, stare.Says));
    }

    [Fact]
    public void The_terms_go_on_for_ever()
    {
        var terms = new Terms();
        foreach (var clause in Terms.Clauses) { Assert.Equal(clause, terms.Clause); terms.Accept(); }
        Assert.Equal((Terms.Clauses.Count + 1, Terms.Clauses[0]), (terms.Number, terms.Clause));
    }

    [Fact]
    public void The_pleas_go_round()
    {
        var button = new TheButton();
        foreach (var plea in TheButton.Pleas) { Assert.Equal(plea, button.Plea); button.Press(); }
        Assert.Equal("don't", button.Plea);
    }

    [Fact]
    public void A_prophecy_takes_an_unbroken_hold()
    {
        var time = new FakeTimeProvider();
        var fortune = new FortuneTeller(new Loaded(), time, () => { });
        _ = fortune.Press();
        Run(time, 1000);
        fortune.Release();
        Run(time, 1000);
        Assert.Equal("the spirits require more thumb", fortune.Says);
        _ = fortune.Press();
        Run(time, 1600);
        Assert.Equal("on a tuesday, a goose will recognise you", fortune.Says);
    }

    [Fact]
    public void What_is_not_a_sheep_is_not_counted()
    {
        var sheep = new SheepCount(new Loaded());   // an intruder after every sheep
        sheep.Tap();
        Assert.NotNull(sheep.Other);
        sheep.Tap();
        Assert.Equal((1, null, "that is a goat"), (sheep.Count, sheep.Other, sheep.Says));
    }

    [Fact]
    public void The_clock_hides_after_three_seconds()
    {
        var time = new FakeTimeProvider();
        var game = new StopAtTen(time, () => { });
        _ = game.Press();
        Run(time, 2000);
        Assert.Equal("2.00", game.Clock);
        Run(time, 2000);
        Assert.Equal("?.??", game.Clock);
        Run(time, 6000);
        _ = game.Press();
        Assert.Equal(("10.00", "witchcraft"), (game.Clock, game.Says));
    }

    [Fact]
    public void A_whole_circle_scores_and_half_of_one_does_not()
    {
        (double, double)[] Arc(int steps) =>
            [.. Enumerable.Range(0, steps + 1).Select(i => (90 + 60 * Math.Cos(i * Math.PI / 30), 90 + 60 * Math.Sin(i * Math.PI / 30)))];
        Assert.Equal(100, CircleTrace.Score(Arc(60)));
        Assert.True(CircleTrace.Score(Arc(30)) < 20);
        Assert.Null(CircleTrace.Score(Arc(5)));
    }

    [Fact]
    public void Higher_or_lower_never_repeats_a_number()
    {
        var game = new HigherLower(new Random(1));
        for (var i = 0; i < 2000; i++)
        {
            var was = game.Number;
            game.Guess(true);
            Assert.NotEqual(was, game.Number);
            Assert.InRange(game.Number, 1, 100);
            Assert.Equal(game.Number > was, game.Says == "yes");
        }
    }

    [Fact]
    public void Simon_grows_by_one_until_you_miss()
    {
        var time = new FakeTimeProvider();
        var simon = new Simon(new Random(1), time, () => { });
        _ = simon.Start();
        Run(time, 2000);
        _ = simon.Press(simon.Sequence[0]);
        Assert.Equal(2, simon.Sequence.Count);
        Run(time, 3000);
        _ = simon.Press((simon.Sequence[0] + 1) % 4);
        Assert.Equal((false, "no. you managed 1"), (simon.Playing, simon.Says));
    }

    [Fact]
    public void Simon_lights_the_pad_you_touch_and_only_while_it_is_listening()
    {
        var time = new FakeTimeProvider();
        var simon = new Simon(new Random(1), time, () => { });
        _ = simon.Start();
        _ = simon.Press(0);
        Assert.Null(simon.Lit);                           // still showing the pattern: touches do nothing

        Run(time, 2000);
        Assert.True(simon.Listening);
        Assert.Null(simon.Lit);
        var first = simon.Sequence[0];
        _ = simon.Press(first);
        Assert.Equal(first, simon.Lit);                   // lit the moment you touch it
        Run(time, 300);
        Assert.Null(simon.Lit);                           // and goes out again

        Run(time, 3000);
        _ = simon.Press((simon.Sequence[0] + 1) % 4);
        Assert.NotNull(simon.Lit);                        // a wrong touch lights too
        Run(time, 300);
        Assert.Null(simon.Lit);
    }

    [Fact]
    public void Simon_a_quick_second_touch_is_not_put_out_by_the_first()
    {
        var time = new FakeTimeProvider();
        var simon = new Simon(new Random(1), time, () => { });
        _ = simon.Start();
        Run(time, 2000);
        _ = simon.Press(simon.Sequence[0]);               // round two starts at once; sequence now has two
        Run(time, 4000);
        Assert.True(simon.Listening);
        _ = simon.Press(simon.Sequence[0]);
        Run(time, 150);
        _ = simon.Press(simon.Sequence[1]);
        Run(time, 100);                                    // the first touch's light would end here
        Assert.Equal(simon.Sequence[1], simon.Lit);
        Run(time, 200);
        Assert.Null(simon.Lit);
    }
}
