using static Nightglass.Engine.RoleId;
using static Nightglass.Engine.Tests.TestKit;

namespace Nightglass.Engine.Tests;

/// <summary>Wave 2: Spy, Wolf Shaman, Apprentice Jester, Matchmaker, Protector.</summary>
public class Wave2Tests
{
    [Fact]
    public void Night_order_puts_the_new_roles_in_their_slots()
    {
        Assert.Equal(
            [Mimic, Werewolf, WolfShaman, Henchman, ApprenticeJester, Sibling, Matchmaker, Seer, Gravedigger, Pickpocket,
             Meddler, Weathervane, Sleepwalker, NightWatch],
            Roles.NightPlan(Enum.GetValues<RoleId>()));
        Assert.Equal(Werewolf, Roles.StepOf(Spy));
        Assert.Null(Roles.StepOf(Protector));
    }

    // ── Spy ──────────────────────────────────────────────────────────────

    [Fact]
    public void Spy_wakes_with_the_wolves_who_take_it_for_one_of_their_own()
    {
        var game = Deal(Werewolf, Spy, Villager, Seer, Villager, Werewolf, Henchman);
        Assert.Equal([1], game.Events.OfType<WerewolvesWoke>().Single(w => w.Seat == 0).OtherWolves);
        Assert.Equal([0], game.Events.Single<SpyWoke>().Wolves);

        // The lone real wolf isn't alone, so it taps blind like a paired wolf and can't skip.
        var wolf = game.GetPrompt(0)!;
        Assert.True(wolf.Blind);
        Assert.False(wolf.CanPass);
        Assert.Equal("This action can't be skipped.", game.Rejects(new Pass(0)));

        var spy = game.GetPrompt(1)!;
        Assert.False(spy.IsDecoy);
        Assert.True(spy.Blind);
        Assert.Equal(Spy, spy.ActingAs);

        Assert.Empty(game.Ok(new ChooseCenter(0, [0])).OfType<CardViewed>());
        Assert.Empty(game.Ok(new ChooseCenter(1, [1])).OfType<CardViewed>());
        Assert.True(game.IsStepComplete);
    }

    [Fact]
    public void Spy_alone_learns_no_wolves_are_among_the_players_and_sees_no_card()
    {
        var game = Deal(Spy, Villager, Seer, Werewolf, Werewolf, Villager);
        Assert.Empty(game.Events.Single<SpyWoke>().Wolves);
        Assert.True(game.GetPrompt(0)!.Blind);
        Assert.Empty(game.Ok(new ChooseCenter(0, [0])).OfType<CardViewed>());
    }

    [Fact]
    public void Henchman_sees_the_spy_as_a_werewolf()
    {
        var game = Deal(Werewolf, Spy, Henchman, Villager, Seer, Villager, Werewolf);
        game.SkipTo(Henchman);
        Assert.Equal([0, 1], game.Events.Single<HenchmanSawWolves>().Wolves);
    }

    [Fact]
    public void Spy_without_werewolves_in_the_roster_never_wakes()
    {
        var game = Deal(Spy, Villager, Seer, Villager, Villager, Hunter);
        Assert.Equal([Seer], game.NightPlan);
        Assert.Empty(game.Events.OfType<SpyWoke>());
    }

    [Fact]
    public void Spy_is_village_so_killing_it_doesnt_stop_the_wolves()
    {
        var game = Deal(Werewolf, Spy, Villager, Villager, Seer, Villager, Werewolf);
        var o = game.Vote(V(1), V(0), V(1), V(1));
        Assert.Equal([1], o.Dead);
        Assert.Equal([Team.Wolves], o.WinningTeams);
    }

    // ── Wolf Shaman ──────────────────────────────────────────────────────

    [Fact]
    public void Shaman_sees_the_wolves_with_the_spy_picked_out()
    {
        var game = Deal(Werewolf, Spy, WolfShaman, Villager, Seer, Villager, Werewolf);
        Assert.Equal([Werewolf, WolfShaman, Seer], game.NightPlan);
        // The Shaman doesn't wake with the wolves.
        Assert.Equal([1], game.Events.OfType<WerewolvesWoke>().Single().OtherWolves);

        game.SkipTo(WolfShaman);
        var saw = game.Events.Single<ShamanSaw>();
        Assert.Equal(2, saw.Seat);
        Assert.Equal([0], saw.Wolves);
        Assert.Equal([1], saw.Spies);
        Assert.Equal([2], saw.Visibility.Seats);

        Assert.Equal(PromptKind.Acknowledge, game.GetPrompt(2)!.Kind);
        Assert.Equal("This action can't be skipped.", game.Rejects(new Pass(2)));
        game.Ok(new Acknowledge(2));
        Assert.True(game.IsStepComplete);
    }

    [Fact]
    public void Shaman_learns_when_there_is_no_spy_among_the_players()
    {
        var game = Deal(Werewolf, WolfShaman, Villager, Seer, Spy, Villager, Werewolf);
        game.SkipTo(WolfShaman);
        var saw = game.Events.Single<ShamanSaw>();
        Assert.Equal([0], saw.Wolves);
        Assert.Empty(saw.Spies);
    }

    [Fact]
    public void Henchman_does_not_see_the_shaman()
    {
        var game = Deal(Werewolf, WolfShaman, Henchman, Villager, Seer, Villager, Werewolf);
        game.SkipTo(Henchman);
        Assert.Equal([0], game.Events.Single<HenchmanSawWolves>().Wolves);
    }

    [Fact]
    public void Shaman_dying_is_not_a_wolf_dying()
    {
        var game = Deal(Werewolf, WolfShaman, Villager, Villager, Seer, Spy, Villager);
        var o = game.Vote(V(1), V(2), V(1), V(1));
        Assert.Equal([1], o.Dead);
        Assert.Equal([0, 1], o.Winners);
        Assert.Equal([Team.Wolves], o.WinningTeams);
    }

    [Fact]
    public void Without_a_werewolf_among_players_the_shaman_wins_if_someone_off_the_wolf_team_dies()
    {
        RoleId[] center = [Werewolf, Werewolf, Seer];
        Assert.Contains(0, WinResolver.Resolve([WolfShaman, Henchman, Villager], center, [2]).Winners);
        Assert.DoesNotContain(0, WinResolver.Resolve([WolfShaman, Henchman, Villager], center, [1]).Winners);
        Assert.DoesNotContain(0, WinResolver.Resolve([WolfShaman, Henchman, Villager], center, []).Winners);
        // Same rule as the Henchman's.
        Assert.DoesNotContain(1, WinResolver.Resolve([WolfShaman, Henchman, Villager], center, [0]).Winners);
    }

    // ── Apprentice Jester ────────────────────────────────────────────────

    [Fact]
    public void Apprentice_sees_the_jester_who_doesnt_see_them()
    {
        var game = Deal(ApprenticeJester, Jester, Werewolf, Villager, Seer, Villager, Werewolf);
        game.SkipTo(ApprenticeJester);
        var saw = game.Events.Single<ApprenticeSawJester>();
        Assert.Equal(0, saw.Seat);
        Assert.Equal([1], saw.Jesters);
        Assert.DoesNotContain(game.VisibleEvents(1), e => e is ApprenticeSawJester);
        Assert.Equal("This action can't be skipped.", game.Rejects(new Pass(0)));
    }

    [Fact]
    public void Apprentice_wins_when_the_jester_dies()
    {
        var game = Deal(ApprenticeJester, Jester, Werewolf, Villager, Seer, Villager, Werewolf);
        var o = game.Vote(V(1), V(0), V(1), V(1));
        Assert.Equal([1], o.Dead);
        Assert.Contains(0, o.Winners);
        Assert.Contains(1, o.Winners);
        Assert.Contains(2, o.Winners); // the wolves too: no Werewolf died
    }

    [Fact]
    public void Apprentice_loses_by_dying_while_a_jester_is_in_play()
    {
        var game = Deal(ApprenticeJester, Jester, Werewolf, Villager, Seer, Villager, Werewolf);
        var o = game.Vote(V(2), V(0), V(0), V(0));
        Assert.Equal([0], o.Dead);
        Assert.DoesNotContain(0, o.Winners);
    }

    [Fact]
    public void With_no_jester_among_players_the_apprentice_is_the_jester()
    {
        var game = Deal(ApprenticeJester, Werewolf, Villager, Seer, Jester, Villager, Villager);
        game.SkipTo(ApprenticeJester);
        Assert.Empty(game.Events.Single<ApprenticeSawJester>().Jesters);
        var o = game.Vote(V(1), V(0), V(0), V(0));
        Assert.Equal([0], o.Dead);
        Assert.Contains(0, o.Winners);
    }

    [Fact]
    public void A_mimic_jester_counts_as_the_jester()
    {
        var game = Deal(Mimic, Jester, ApprenticeJester, Werewolf, Villager, Seer, Villager, Werewolf);
        game.Ok(new ChoosePlayers(0, [1]));
        game.SkipTo(ApprenticeJester);
        Assert.Equal([0, 1], game.Events.Single<ApprenticeSawJester>().Jesters);
        // Only the Mimic-Jester dies: still a Jester dying.
        var o = game.Vote(V(3), V(0), V(0), V(0), V(0));
        Assert.Equal([0], o.Dead);
        Assert.Contains(2, o.Winners);
    }

    // ── Matchmaker ───────────────────────────────────────────────────────

    [Fact]
    public void Matchmaker_binds_two_players_and_only_they_know()
    {
        var game = Deal(Matchmaker, Werewolf, Villager, Seer, Villager, Villager, Hunter);
        game.SkipTo(Matchmaker);
        var prompt = game.GetPrompt(0)!;
        Assert.Equal(2, prompt.Count);
        Assert.True(prompt.AllowSelf);
        Assert.True(prompt.CanPass);

        Assert.Equal("That isn't a valid Matchmaker action.", game.Rejects(new ChoosePlayers(0, [1, 1])));
        var bound = game.Ok(new ChoosePlayers(0, [1, 2])).Single<PlayersBound>();
        Assert.Equal((1, 2), (bound.A, bound.B));
        Assert.Equal([0], bound.Visibility.Seats);
        Assert.DoesNotContain(game.VisibleEvents(1), e => e is PlayersBound);
        Assert.DoesNotContain(game.VisibleEvents(2), e => e is PlayersBound);
    }

    [Fact]
    public void A_bound_partner_dies_too()
    {
        var game = Deal(Matchmaker, Werewolf, Villager, Seer, Villager, Villager, Hunter);
        game.SkipTo(Matchmaker);
        game.Ok(new ChoosePlayers(0, [1, 2]));
        var o = game.Vote(V(2), V(2), V(1), V(2));
        Assert.Equal([1, 2], o.Dead);
        var bond = game.Events.OfType<PlayerDied>().Single(d => d.Seat == 1);
        Assert.Equal(DeathCause.Bond, bond.Cause);
        Assert.Equal(2, bond.CausedBy);
        Assert.Equal([Team.Village], o.WinningTeams); // the Werewolf died with its partner
    }

    [Fact]
    public void Matchmaker_may_bind_themselves()
    {
        var game = Deal(Matchmaker, Werewolf, Villager, Seer, Villager, Villager, Hunter);
        game.SkipTo(Matchmaker);
        game.Ok(new ChoosePlayers(0, [0, 1]));
        var o = game.Vote(V(1), V(0), V(0), V(0));
        Assert.Equal([0, 1], o.Dead);
    }

    [Fact]
    public void Bonds_and_the_hunter_chain_together()
    {
        // P3 is voted out, takes bound P1 (the Hunter) with them, whose shot takes P2 (a Werewolf).
        var game = Deal(Matchmaker, Hunter, Werewolf, Villager, Villager, Seer, Villager, Gravedigger);
        game.SkipTo(Matchmaker);
        game.Ok(new ChoosePlayers(0, [3, 1]));
        var o = game.Vote(V(3), V(2), V(3), V(1), V(3));
        Assert.Equal([1, 2, 3], o.Dead);
        var deaths = game.Events.OfType<PlayerDied>().ToList();
        Assert.Equal([(3, DeathCause.Vote), (1, DeathCause.Bond), (2, DeathCause.Hunter)],
            deaths.Select(d => (d.Seat, d.Cause)));
        Assert.Equal([Team.Village], o.WinningTeams);
    }

    [Fact]
    public void Bonds_travel_with_the_cards()
    {
        var game = Deal(Matchmaker, Werewolf, Villager, Meddler, Villager, Seer, Villager, Hunter);
        game.SkipTo(Matchmaker);
        game.Ok(new ChoosePlayers(0, [1, 2])); // binds the Werewolf card (P1) and a Villager card (P2)
        game.SkipTo(Meddler);
        game.Ok(new ChoosePlayers(3, [1, 4])); // the bound Werewolf card moves to P4
        var o = game.Vote(V(2), V(2), V(4), V(2), V(2));
        Assert.Equal([2, 4], o.Dead); // P4 now holds the bound card; P1 no longer does
        Assert.Equal(2, game.Events.OfType<PlayerDied>().Single(d => d.Seat == 4).CausedBy);
        Assert.Equal([Team.Village], o.WinningTeams);

        // The replay frames carry the bond on the cards (ids are the dealt seats).
        var last = Review.NightFrames(game)[^1];
        Assert.Equal([new CardBond(1, 2)], last.Bonds);
        Assert.Equal(1, last.Players[4].Id);
    }

    [Fact]
    public void A_matchmaker_whose_own_bound_card_is_taken_is_no_longer_bound()
    {
        var game = Deal(Matchmaker, Villager, Pickpocket, Werewolf, Villager, Seer, Villager, Hunter);
        game.SkipTo(Matchmaker);
        game.Ok(new ChoosePlayers(0, [0, 1]));
        game.SkipTo(Pickpocket);
        game.Ok(new ChoosePlayers(2, [0]));
        game.Ok(new PickpocketDecide(2, true)); // the Pickpocket takes the Matchmaker's bound card
        var o = game.Vote(V(1), V(3), V(1), V(1), V(1));
        Assert.Equal([1, 2], o.Dead); // the Pickpocket dies with P1; the Matchmaker lives
    }

    // ── Protector ────────────────────────────────────────────────────────

    [Fact]
    public void Protectors_vote_target_survives_the_vote()
    {
        var game = Deal(Protector, Werewolf, Villager, Villager, Seer, Villager, Gravedigger);
        var o = game.Vote(V(1), NoOne, V(1), V(1));
        Assert.Empty(o.Dead);
        var saved = game.Events.Single<PlayerSaved>();
        Assert.Equal((1, 0), (saved.Seat, saved.Protector));
        Assert.Equal([Team.Wolves], o.WinningTeams);
    }

    [Fact]
    public void In_a_tie_only_the_protected_player_survives()
    {
        var game = Deal(Protector, Werewolf, Villager, Villager, Seer, Villager, Gravedigger);
        var o = game.Vote(V(1), V(2), V(1), V(2));
        Assert.Equal([2], o.Dead);
    }

    [Fact]
    public void Protection_stops_the_hunters_shot_and_a_bond()
    {
        var game = Deal(Protector, Hunter, Villager, Werewolf, Matchmaker, Seer, Villager, Villager);
        game.SkipTo(Matchmaker);
        game.Ok(new ChoosePlayers(4, [1, 2]));
        // P1 (Hunter) is voted out; the shot at P2 and the bond to P2 both fail: the Protector voted P2.
        var o = game.Vote(V(2), V(2), V(1), V(1), V(1));
        Assert.Equal([1], o.Dead);
        Assert.Equal(2, game.Events.Single<PlayerSaved>().Seat); // reported once
    }

    [Fact]
    public void Protection_comes_from_the_final_card()
    {
        // The Pickpocket takes the Protector card, so their vote protects; the original holder's doesn't.
        var game = Deal(Protector, Pickpocket, Werewolf, Villager, Seer, Villager, Villager);
        game.SkipTo(Pickpocket);
        game.Ok(new ChoosePlayers(1, [0]));
        game.Ok(new PickpocketDecide(1, true));
        var o = game.Vote(V(3), V(2), V(3), V(2));
        // P2 and P3 tie; P1 now holds the Protector and voted P2.
        Assert.Equal([3], o.Dead);
    }

    // ── Setup ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(new[] { Spy, Seer, Villager, Villager, Villager, Hunter }, "A Spy without Werewolves")]
    [InlineData(new[] { WolfShaman, Werewolf, Villager, Villager, Villager, Hunter }, "Without a Spy, the Wolf Shaman")]
    [InlineData(new[] { WolfShaman, Spy, Villager, Villager, Villager, Hunter }, "A Wolf Shaman without Werewolves")]
    [InlineData(new[] { ApprenticeJester, Werewolf, Villager, Villager, Villager, Hunter }, "Without a Jester")]
    public void Setup_warns_about_roles_missing_their_partner(RoleId[] roster, string warning)
    {
        var issues = SetupRules.Validate(3, roster);
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Warning && i.Message.StartsWith(warning));
        Assert.True(SetupRules.IsValid(3, roster));
    }
}
