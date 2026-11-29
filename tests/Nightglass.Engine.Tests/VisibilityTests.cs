using static Nightglass.Engine.RoleId;
using static Nightglass.Engine.Tests.TestKit;

namespace Nightglass.Engine.Tests;

/// <summary>A phone must never learn anything its player isn't entitled to.</summary>
public class VisibilityTests
{
    [Fact]
    public void Players_see_only_their_own_dealt_role()
    {
        var game = Deal(Werewolf, Seer, Villager, Meddler, Villager, Werewolf);
        for (var seat = 0; seat < 3; seat++)
        {
            var dealt = game.VisibleEvents(seat).OfType<RoleDealt>().ToList();
            Assert.Equal(seat, Assert.Single(dealt).Seat);
        }
    }

    [Fact]
    public void Center_cards_are_hidden_from_everyone_including_the_table()
    {
        var game = Deal(Werewolf, Seer, Villager, Meddler, Villager, Werewolf);
        for (var seat = 0; seat < 3; seat++)
            Assert.DoesNotContain(game.VisibleEvents(seat), e => e is CenterDealt);
        Assert.DoesNotContain(game.PublicEvents(), e => e is CenterDealt);
    }

    [Fact]
    public void Night_actions_are_private_to_the_actor()
    {
        var game = Deal(Seer, Werewolf, Meddler, Villager, Villager, Villager);
        game.SkipTo(Seer);
        game.Ok(new ChoosePlayers(0, [1]));
        game.Ok(new AdvanceNight());
        game.Ok(new ChoosePlayers(2, [0, 1]));

        Assert.Contains(game.VisibleEvents(0), e => e is CardViewed);
        Assert.DoesNotContain(game.VisibleEvents(1), e => e is CardViewed or CardsSwapped);
        Assert.Contains(game.VisibleEvents(2), e => e is CardsSwapped);
        Assert.DoesNotContain(game.VisibleEvents(2), e => e is CardViewed);
        Assert.DoesNotContain(game.PublicEvents(), e => e is CardViewed or CardsSwapped);
    }

    [Fact]
    public void Public_events_carry_no_seat_specific_night_information()
    {
        var game = RandomBot.PlayRandomGame(new GameSetup(Names(10), Presets.ForPlayers(10)!.Roster), 7, 7);
        var nightPublic = game.Events
            .TakeWhile(e => e is not DayStarted)
            .Where(e => e.Visibility.Kind == VisibilityKind.Public);
        Assert.All(nightPublic, e => Assert.True(e is GameStarted or NightStepStarted or NightStepEnded, e.GetType().Name));
    }

    [Fact]
    public void Everything_is_visible_after_the_game_ends()
    {
        var game = Deal(Seer, Werewolf, Meddler, Villager, Villager, Villager);
        game.Vote(V(1), V(0), V(1));
        Assert.Equal(game.Events.Count, game.VisibleEvents(0).Count);
        Assert.Equal(game.Events.Count, game.PublicEvents().Count);
    }

    [Fact]
    public void What_they_knew_lists_exactly_that_players_private_events()
    {
        var game = Deal(Seer, Werewolf, Meddler, Villager, Villager, Villager);
        game.SkipTo(Seer);
        game.Ok(new ChoosePlayers(0, [1]));
        game.Vote(V(1), V(0), V(1));
        var knew = Review.WhatTheyKnew(game, 0);
        Assert.Contains(knew, e => e is RoleDealt { Seat: 0 });
        Assert.Contains(knew, e => e is CardViewed { Seen: Werewolf });
        Assert.DoesNotContain(knew, e => e is WerewolvesWoke);
    }

    [Fact]
    public void Review_is_unavailable_mid_game()
    {
        var game = Deal(Seer, Werewolf, Meddler, Villager, Villager, Villager);
        Assert.Throws<InvalidOperationException>(() => Review.Table(game));
    }

    [Fact]
    public void Review_table_reports_start_final_vote_and_result()
    {
        var game = Deal(Pickpocket, Werewolf, Villager, Villager, Seer, Villager);
        game.SkipTo(Pickpocket);
        game.Ok(new ChoosePlayers(0, [1]));
        game.Ok(new PickpocketDecide(0, true));
        game.Vote(V(1), V(0), V(0));

        var rows = Review.Table(game);
        Assert.Equal((Pickpocket, Werewolf), (rows[0].Starting, rows[0].Final));
        Assert.True(rows[0].Died);
        Assert.Equal((Werewolf, Pickpocket), (rows[1].Starting, rows[1].Final));
        Assert.True(rows[1].Won);
    }
}
