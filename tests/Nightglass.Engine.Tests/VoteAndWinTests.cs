using static Nightglass.Engine.RoleId;
using static Nightglass.Engine.Tests.TestKit;

namespace Nightglass.Engine.Tests;

public class VoteResolverTests
{
    [Fact]
    public void Most_votes_dies() =>
        Assert.Equal([1], VoteResolver.Deaths([V(1), V(1), V(2), V(1)]));

    [Fact]
    public void Every_player_tied_for_most_dies() =>
        Assert.Equal([1, 2], VoteResolver.Deaths([V(1), V(2), V(1), V(2)]));

    [Fact]
    public void No_one_outright_means_nobody_dies() =>
        Assert.Empty(VoteResolver.Deaths([NoOne, NoOne, V(2), NoOne]));

    [Fact]
    public void No_one_tied_with_a_player_kills_the_player() =>
        Assert.Equal([2], VoteResolver.Deaths([NoOne, NoOne, V(2), V(2)]));

    [Fact]
    public void A_single_dissent_does_not_beat_no_one() =>
        Assert.Empty(VoteResolver.Deaths([NoOne, NoOne, NoOne, NoOne, V(0)]));

    [Fact]
    public void Abstentions_count_for_nobody()
    {
        Assert.Empty(VoteResolver.Deaths([Abstain, Abstain, Abstain]));
        Assert.Equal([0], VoteResolver.Deaths([Abstain, V(0), Abstain]));
    }

    [Fact]
    public void Everyone_getting_one_vote_kills_everyone() =>
        Assert.Equal([0, 1, 2], VoteResolver.Deaths([V(1), V(2), V(0)]));
}

public class VotingFlowTests
{
    private static Game AtVote()
    {
        var game = Deal(Werewolf, Villager, Villager, Seer, Meddler, Villager);
        game.FinishNight();
        game.Ok(new StartVoting());
        return game;
    }

    [Fact]
    public void Cannot_vote_for_yourself_or_lock_without_choosing()
    {
        var game = AtVote();
        game.Rejects(new SelectVote(0, V(0)));
        game.Rejects(new LockVote(0));
    }

    [Fact]
    public void Locked_votes_cannot_change()
    {
        var game = AtVote();
        game.Ok(new SelectVote(0, V(1)));
        game.Ok(new SelectVote(0, V(2)));
        game.Ok(new LockVote(0));
        game.Rejects(new SelectVote(0, V(1)));
        Assert.Equal(1, game.LockedCount);
    }

    [Fact]
    public void Everyone_locking_resolves_immediately()
    {
        var game = AtVote();
        foreach (var (seat, target) in new[] { (0, 1), (1, 0), (2, 0) })
        {
            game.Ok(new SelectVote(seat, V(target)));
            game.Ok(new LockVote(seat));
        }
        Assert.Equal(Phase.Ended, game.Phase);
        Assert.Equal([0], game.Outcome!.Dead);
    }

    [Fact]
    public void Closing_auto_locks_selections_and_abstains_the_rest()
    {
        var game = AtVote();
        game.Ok(new SelectVote(1, V(0))); // selected but never locked
        game.Ok(new CloseVoting());
        Assert.Equal([0], game.Outcome!.Dead);
        var locks = game.Events.OfType<VoteLocked>().ToList();
        Assert.All(locks, l => Assert.True(l.Automatic));
        Assert.Equal(VoteKind.Abstain, game.Events.Single<VotesRevealed>().Votes[0].Kind);
    }

    [Fact]
    public void Votes_are_hidden_until_revealed()
    {
        var game = AtVote();
        game.Ok(new SelectVote(0, V(1)));
        game.Ok(new LockVote(0));
        Assert.DoesNotContain(game.PublicEvents(), e => e is VotesRevealed);
        Assert.Equal(new VoteLocked(0, false), game.PublicEvents().OfType<VoteLocked>().Single() with { Sequence = 0 });
    }

    [Fact]
    public void Hunter_takes_their_target_down_and_chains()
    {
        // Seats: 0 Hunter, 1 Werewolf, 2 Villager, 3 Villager. Center: Seer, Meddler, Villager.
        var game = Deal(Hunter, Werewolf, Villager, Villager, Seer, Meddler, Villager);
        var outcome = game.Vote(V(1), V(0), V(0), V(0));
        Assert.Equal([0, 1], outcome.Dead);
        var hunterDeath = game.Events.OfType<PlayerDied>().Single(d => d.Cause == DeathCause.Hunter);
        Assert.Equal((1, 0), (hunterDeath.Seat, hunterDeath.CausedBy!.Value));
        Assert.Contains(0, outcome.Winners); // a Werewolf died: village wins
    }
}

public class WinResolverTests
{
    private static Outcome Resolve(RoleId[] finals, params int[] dead) =>
        WinResolver.Resolve(finals, [Villager, Villager, Villager], dead);

    [Fact]
    public void Village_wins_when_a_werewolf_dies()
    {
        var o = Resolve([Werewolf, Villager, Seer], 0);
        Assert.Equal([1, 2], o.Winners);
        Assert.Equal([Team.Village], o.WinningTeams);
    }

    [Fact]
    public void Wolves_win_when_no_werewolf_dies()
    {
        var o = Resolve([Werewolf, Henchman, Seer, Villager], 3);
        Assert.Equal([0, 1], o.Winners);
    }

    [Fact]
    public void Henchman_dying_is_still_a_wolf_win()
    {
        var o = Resolve([Werewolf, Henchman, Seer], 1);
        Assert.Equal([0, 1], o.Winners);
    }

    [Fact]
    public void No_wolves_among_players_and_nobody_dies_is_a_village_win()
    {
        var o = Resolve([Villager, Seer, Meddler]);
        Assert.Equal([0, 1, 2], o.Winners);
    }

    [Fact]
    public void No_wolves_among_players_and_someone_dies_is_a_village_loss()
    {
        var o = Resolve([Villager, Seer, Meddler], 0);
        Assert.Empty(o.Winners);
    }

    [Fact]
    public void Henchman_without_wolves_wins_if_someone_else_dies()
    {
        Assert.Equal([0], Resolve([Henchman, Seer, Villager], 1).Winners);
        Assert.Equal([1, 2], Resolve([Henchman, Seer, Villager]).Winners.Order()); // nobody died: village wins
        Assert.Empty(Resolve([Henchman, Seer, Villager], 0).Winners);
    }

    [Fact]
    public void Jester_wins_by_dying_and_wolves_still_win_if_no_wolf_dies()
    {
        var o = Resolve([Jester, Werewolf, Villager], 0);
        Assert.Equal([0, 1], o.Winners);
        Assert.Equal([Team.Wolves, Team.Solo], o.WinningTeams);
    }

    [Fact]
    public void Jester_and_village_can_both_win()
    {
        var o = Resolve([Jester, Werewolf, Villager], 0, 1);
        Assert.Equal([0, 2], o.Winners);
    }

    [Fact]
    public void Living_jester_loses()
    {
        Assert.DoesNotContain(0, Resolve([Jester, Werewolf, Villager], 1).Winners);
    }

    [Fact]
    public void Team_comes_from_the_final_card()
    {
        // The Pickpocket stole a Werewolf: they're a wolf now.
        var game = Deal(Pickpocket, Werewolf, Villager, Villager, Seer, Villager);
        game.SkipTo(Pickpocket);
        game.Ok(new ChoosePlayers(0, [1]));
        game.Ok(new PickpocketDecide(0, true));
        var o = game.Vote(V(2), V(2), V(0));
        Assert.Equal([2], o.Dead);
        Assert.Equal([0], o.Winners);
    }
}
