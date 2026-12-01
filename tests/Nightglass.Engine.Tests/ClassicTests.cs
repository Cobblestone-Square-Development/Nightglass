using Nightglass.Engine;

namespace Nightglass.Engine.Tests;

/// <summary>Classic Werewolf: Werewolves and Villagers over many nights and days, roles hidden until the end.</summary>
public class ClassicTests
{
    private static readonly string[] Six = ["Ada", "Bram", "Cleo", "Dev", "Elif", "Finn"];

    // Seats 0 and 1 are the wolves.
    private static ClassicGame SixPlayers() => ClassicGame.CreateWithDeal(Six,
        [RoleId.Werewolf, RoleId.Werewolf, RoleId.Villager, RoleId.Villager, RoleId.Villager, RoleId.Villager]);

    private static void Ok(ClassicGame g, Command c) =>
        Assert.True(g.Execute(c).IsAccepted, $"{c} was rejected: {(g.Execute(c) as CommandResult.Rejected)?.Reason}");

    /// <summary>Everyone alive but the wolves answers their question (the next living seat), and the wolves agree on
    /// <paramref name="victim"/>.</summary>
    private static void Night(ClassicGame g, int? victim)
    {
        foreach (var s in g.Living.Where(s => !g.IsWolf(s)))
        {
            var next = g.Living.First(o => o != s);
            Ok(g, new NameSuspect(s, next));
        }
        if (victim is { } v) Ok(g, new ChoosePlayers(g.Chooser!.Value, [v]));
        Ok(g, victim is null ? new ForceAdvanceNight() : new AdvanceNight());
    }

    private static void Vote(ClassicGame g, Func<int, VoteChoice> choose)
    {
        foreach (var s in g.Living.ToList())
        {
            if (g.Phase != Phase.Voting) return;
            Ok(g, new SelectVote(s, choose(s)));
            Ok(g, new LockVote(s));
        }
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(8, 2)]
    [InlineData(9, 3)]
    [InlineData(12, 4)]
    public void The_roster_is_werewolves_and_villagers(int players, int wolves)
    {
        var roster = ClassicRules.Roster(players);
        Assert.Equal(players, roster.Count);
        Assert.Equal(wolves, roster.Count(r => r == RoleId.Werewolf));
        Assert.Equal(players - wolves, roster.Count(r => r == RoleId.Villager));
    }

    [Fact]
    public void Three_players_is_too_few()
    {
        Assert.NotEmpty(ClassicRules.Validate(3));
        Assert.Empty(ClassicRules.Validate(4));
    }

    [Fact]
    public void The_werewolves_know_each_other_and_nobody_else_learns_a_role()
    {
        var g = SixPlayers();
        var woke = g.Events.OfType<WerewolvesWoke>().ToList();
        Assert.Equal(2, woke.Count);
        Assert.All(woke, w => Assert.Equal(VisibilityKind.Private, w.Visibility.Kind));
        Assert.Equal([1], woke.Single(w => w.Seat == 0).OtherWolves);
        Assert.DoesNotContain(g.Events, e => e is RoleDealt { Visibility.Kind: VisibilityKind.Public });
    }

    [Fact]
    public void Every_living_player_gets_the_same_kind_of_prompt_at_night()
    {
        var g = SixPlayers();
        for (var s = 0; s < 6; s++)
        {
            var p = g.GetPrompt(s);
            Assert.NotNull(p);
            Assert.Equal(PromptKind.ChoosePlayers, p!.Kind);
            Assert.Equal(1, p.Count);
            Assert.Equal(s != g.Chooser, p.IsDecoy);
        }
    }

    [Fact]
    public void The_night_waits_for_the_chosen_wolf_and_for_everyone_else_to_answer()
    {
        var g = SixPlayers();
        var chooser = g.Chooser!.Value;
        var other = 1 - chooser;
        Assert.False(g.Execute(new ChoosePlayers(other, [3])).IsAccepted);    // only one wolf chooses
        Assert.False(g.IsStepComplete);
        Ok(g, new ChoosePlayers(chooser, [2]));
        Assert.False(g.Execute(new ChoosePlayers(chooser, [3])).IsAccepted);  // a confirmed kill is final
        Assert.False(g.IsStepComplete);              // the questions aren't answered yet
        foreach (var s in new[] { 2, 3, 4, 5 }) Ok(g, new NameSuspect(s, s == 4 ? 5 : 4));
        Assert.True(g.IsStepComplete);               // the wolves don't answer
        Ok(g, new AdvanceNight());
        Assert.Equal(Phase.Day, g.Phase);
        Assert.False(g.IsAlive(2));
        var dawn = g.Dawns.Single();
        Assert.Equal(2, dawn.Killed);
        Assert.Equal(4, dawn.Answers.Count);
        Assert.Equal([4, 4, 4, 5], dawn.Answers.Select(a => a.Seat).Order().ToList());
        Assert.Equal(4, dawn.Answers.Select(a => a.Question).Distinct().Count());
    }

    [Fact]
    public void The_wolves_take_turns_choosing()
    {
        var g = SixPlayers();
        var first = g.Chooser!.Value;
        Assert.True(g.IsWolf(first));
        Night(g, victim: 2);
        Ok(g, new StartVoting());
        Vote(g, _ => VoteChoice.NoOne);
        Assert.Equal(Phase.Night, g.Phase);
        Assert.Equal(1 - first, g.Chooser);
    }

    [Fact]
    public void Werewolves_get_no_question_and_cant_answer()
    {
        var g = SixPlayers();
        Assert.Null(g.QuestionFor(0));
        Assert.Null(g.QuestionFor(1));
        Assert.False(g.Execute(new NameSuspect(0, 2)).IsAccepted);
    }

    [Fact]
    public void Everyone_gets_a_different_question_each_night()
    {
        var g = SixPlayers();
        var first = new[] { 2, 3, 4, 5 }.Select(s => g.QuestionFor(s)!).ToList();
        Assert.All(first, q => Assert.Contains(q, ClassicQuestions.All));
        Assert.Equal(4, first.Distinct().Count());
        Night(g, victim: 2);
        Assert.Equal(first.Skip(1).Order().ToList(), g.Dawns[0].Answers.Select(a => a.Question).Where(q => q != first[0]).Order().ToList());
        Ok(g, new StartVoting());
        Vote(g, _ => VoteChoice.NoOne);              // nobody voted out: night 2
        Assert.Equal(Phase.Night, g.Phase);
        Assert.NotEqual(first[1], g.QuestionFor(3));
        Assert.Null(g.QuestionFor(2));               // killed in the night
    }

    [Fact]
    public void Questions_never_repeat_at_one_table_in_a_night()
    {
        for (var players = ClassicRules.MinPlayers; players <= ClassicRules.MaxPlayers; players++)
            for (var day = 1; day <= 6; day++)
            {
                var n = players;
                var d = day;
                var qs = Enumerable.Range(0, n).Select(s => ClassicQuestions.For(42, d, s, n)).ToList();
                Assert.Equal(n, qs.Distinct().Count());
            }
        Assert.NotEqual(ClassicQuestions.For(42, 1, 0, 6), ClassicQuestions.For(42, 2, 0, 6));
    }

    [Fact]
    public void Only_werewolves_pick_and_never_a_fellow_wolf()
    {
        var g = SixPlayers();
        Assert.False(g.Execute(new ChoosePlayers(2, [3])).IsAccepted);
        Assert.False(g.Execute(new ChoosePlayers(0, [1])).IsAccepted);
        Assert.False(g.Execute(new NameSuspect(2, 2)).IsAccepted);
        Assert.False(g.Execute(new AdvanceNight()).IsAccepted);
    }

    [Fact]
    public void Forced_before_the_wolf_chooses_kills_nobody()
    {
        var g = SixPlayers();
        Ok(g, new ForceAdvanceNight());
        Assert.Null(g.Dawns.Single().Killed);
        Assert.Equal(6, g.Living.Count);
    }

    [Fact]
    public void The_most_voted_player_is_out_and_the_next_night_begins()
    {
        var g = SixPlayers();
        Night(g, 2);
        Ok(g, new StartVoting());
        Assert.Equal([0, 1, 3, 4, 5], g.Candidates);
        Vote(g, s => s == 1 ? VoteChoice.For(4) : VoteChoice.For(1));   // a werewolf is voted out
        Assert.False(g.IsAlive(1));
        Assert.Equal(Phase.Night, g.Phase);
        Assert.Equal(2, g.Day);
        Assert.True(g.Deaths.Last().ByVote);
    }

    [Fact]
    public void No_one_tying_the_leader_saves_everyone()
    {
        var g = SixPlayers();
        Night(g, 2);
        Ok(g, new StartVoting());
        // 0, 1 → Finn; 3, 4 → no one; 5 → Dev
        Vote(g, s => s is 0 or 1 ? VoteChoice.For(5) : s == 5 ? VoteChoice.For(3) : VoteChoice.NoOne);
        Assert.Equal(5, g.Living.Count);
        Assert.Equal(Phase.Night, g.Phase);
    }

    [Fact]
    public void A_tie_goes_to_a_revote_between_the_tied_and_a_second_tie_kills_nobody()
    {
        var g = SixPlayers();
        Night(g, 2);
        Ok(g, new StartVoting());
        // Dev and Finn get two votes each; Elif votes Ada.
        Vote(g, s => s switch { 0 => VoteChoice.For(3), 1 => VoteChoice.For(5), 3 => VoteChoice.For(5), 5 => VoteChoice.For(3), _ => VoteChoice.For(0) });
        Assert.Equal(Phase.Voting, g.Phase);
        Assert.Equal(2, g.VoteRound);
        Assert.Equal([3, 5], g.Candidates);
        Assert.False(g.Execute(new SelectVote(0, VoteChoice.For(4))).IsAccepted);   // not a candidate

        Vote(g, s => s is 0 or 3 ? VoteChoice.For(5) : s is 1 or 5 ? VoteChoice.For(3) : VoteChoice.NoOne);
        Assert.Equal(Phase.Night, g.Phase);
        Assert.Equal(5, g.Living.Count);
    }

    [Fact]
    public void The_revote_can_decide()
    {
        var g = SixPlayers();
        Night(g, 2);
        Ok(g, new StartVoting());
        Vote(g, s => s switch { 0 => VoteChoice.For(3), 1 => VoteChoice.For(5), 3 => VoteChoice.For(5), 5 => VoteChoice.For(3), _ => VoteChoice.For(0) });
        Assert.Equal(2, g.VoteRound);
        Vote(g, s => s == 3 ? VoteChoice.For(5) : VoteChoice.For(3));
        Assert.False(g.IsAlive(3));
    }

    [Fact]
    public void The_village_wins_when_the_last_werewolf_is_voted_out()
    {
        var g = ClassicGame.CreateWithDeal(["A", "B", "C", "D"], [RoleId.Werewolf, RoleId.Villager, RoleId.Villager, RoleId.Villager]);
        Night(g, 1);
        Ok(g, new StartVoting());
        Vote(g, s => s == 0 ? VoteChoice.For(2) : VoteChoice.For(0));
        Assert.Equal(Phase.Ended, g.Phase);
        Assert.Equal([Team.Village], g.Outcome!.WinningTeams);
        Assert.Equal([2, 3], g.Outcome.Winners.Where(g.IsAlive));
        Assert.Contains(1, g.Outcome.Winners);                    // dead villagers win with the village
        Assert.DoesNotContain(0, g.Outcome.Winners);
    }

    [Fact]
    public void The_werewolves_win_when_they_are_as_many_as_everyone_else()
    {
        var g = ClassicGame.CreateWithDeal(["A", "B", "C", "D"], [RoleId.Werewolf, RoleId.Villager, RoleId.Villager, RoleId.Villager]);
        Night(g, 1);                                                 // 1 wolf, 2 villagers
        Ok(g, new StartVoting());
        Vote(g, s => s == 2 ? VoteChoice.For(3) : VoteChoice.For(2)); // a villager voted out: 1 v 1
        Assert.Equal(Phase.Ended, g.Phase);
        Assert.Equal([Team.Wolves], g.Outcome!.WinningTeams);
        Assert.Equal([0], g.Outcome.Winners);
    }

    [Fact]
    public void Dead_players_get_no_prompt_and_cannot_vote()
    {
        var g = SixPlayers();
        Night(g, 2);
        Assert.Null(g.GetPrompt(2));
        Ok(g, new StartVoting());
        Assert.DoesNotContain(2, g.Candidates);
        Assert.False(g.Execute(new SelectVote(2, VoteChoice.For(0))).IsAccepted);
    }

    [Fact]
    public void The_review_reveals_every_role_at_the_end()
    {
        var g = ClassicGame.CreateWithDeal(["A", "B", "C", "D"], [RoleId.Werewolf, RoleId.Villager, RoleId.Villager, RoleId.Villager]);
        Assert.Throws<InvalidOperationException>(() => g.ReviewTable());
        Night(g, 1);
        Ok(g, new StartVoting());
        Vote(g, s => s == 0 ? VoteChoice.For(2) : VoteChoice.For(0));
        var table = g.ReviewTable();
        Assert.Equal(RoleId.Werewolf, table[0].Final);
        Assert.True(table[0].Died);
        Assert.True(table[1].Died);
        Assert.True(table[2].Won);
    }

    [Fact]
    public void Random_games_always_end_with_one_side_winning()
    {
        for (ulong seed = 1; seed <= 2000; seed++)
        {
            var players = Enumerable.Range(0, 4 + (int)(seed % 9)).Select(i => $"P{i}").ToList();
            var g = ClassicBot.PlayRandomGame(players, seed, seed * 7919);
            Assert.Equal(Phase.Ended, g.Phase);
            var o = g.Outcome!;
            var team = Assert.Single(o.WinningTeams);
            var wolvesAlive = g.Living.Count(g.IsWolf);
            if (team == Team.Village) Assert.Equal(0, wolvesAlive);
            else Assert.True(wolvesAlive >= g.Living.Count - wolvesAlive);
            Assert.All(o.Winners, s => Assert.Equal(team == Team.Wolves, g.IsWolf(s)));
            Assert.Equal(players.Count - g.Living.Count, g.Deaths.Count);
        }
    }
}
