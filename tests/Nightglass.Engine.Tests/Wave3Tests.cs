using static Nightglass.Engine.RoleId;
using static Nightglass.Engine.Tests.TestKit;

namespace Nightglass.Engine.Tests;

/// <summary>Wave 3: the Weathervane, the first role that uses the seating ring.</summary>
public class Wave3Tests
{
    [Fact]
    public void Weathervane_wakes_after_the_meddler_and_before_the_sleepwalker()
    {
        var plan = Roles.NightPlan([Sleepwalker, Weathervane, Meddler, NightWatch]);
        Assert.Equal([Meddler, Weathervane, Sleepwalker, NightWatch], plan);
        Assert.True(Roles.Get(Weathervane).MovesCards);
    }

    [Fact]
    public void Wind_moves_skip_the_weathervane()
    {
        // Seats 0..4, the Weathervane at 2: the ring of the others is 0, 1, 3, 4.
        Assert.Equal([(0, 1), (1, 3), (3, 4), (4, 0)], Seating.WindMoves(5, 2, clockwise: true));
        Assert.Equal([(0, 4), (1, 0), (3, 1), (4, 3)], Seating.WindMoves(5, 2, clockwise: false));
    }

    [Fact]
    public void Clockwise_passes_every_other_card_to_the_next_seat()
    {
        // Seats: 0 Werewolf, 1 Weathervane, 2 Seer, 3 Villager, 4 Hunter.
        var game = Deal(Werewolf, Weathervane, Seer, Villager, Hunter, Villager, Villager, Gravedigger);
        game.SkipTo(Weathervane);
        var prompt = game.GetPrompt(1)!;
        Assert.Equal((PromptKind.ChooseDirection, false, true), (prompt.Kind, prompt.IsDecoy, prompt.CanPass));

        var turned = game.Ok(new TurnWind(1, Clockwise: true)).Single<WindTurned>();
        Assert.Equal((1, Weathervane, true), (turned.Seat, turned.ActingAs, turned.Clockwise));
        Assert.Equal([1], turned.Visibility.Seats);

        Assert.Equal([Hunter, Weathervane, Werewolf, Seer, Villager],
            Enumerable.Range(0, 5).Select(game.RoleAt).ToArray());
    }

    [Fact]
    public void Counter_clockwise_passes_every_other_card_to_the_previous_seat()
    {
        var game = Deal(Werewolf, Weathervane, Seer, Villager, Hunter, Villager, Villager, Gravedigger);
        game.SkipTo(Weathervane);
        game.Ok(new TurnWind(1, Clockwise: false));
        Assert.Equal([Seer, Weathervane, Villager, Hunter, Werewolf],
            Enumerable.Range(0, 5).Select(game.RoleAt).ToArray());
    }

    [Fact]
    public void Everyone_else_gets_a_decoy_of_the_same_shape()
    {
        var game = Deal(Werewolf, Weathervane, Seer, Villager, Villager, Villager);
        game.SkipTo(Weathervane);
        var decoy = game.GetPrompt(0)!;
        Assert.Equal((PromptKind.ChooseDirection, true), (decoy.Kind, decoy.IsDecoy));
        Assert.Equal("It is not your turn.", game.Rejects(new TurnWind(0, true)));
    }

    [Fact]
    public void Weathervane_may_leave_the_wind_alone()
    {
        var game = Deal(Werewolf, Weathervane, Seer, Villager, Villager, Villager);
        game.SkipTo(Weathervane);
        game.Ok(new Pass(1));
        Assert.Empty(game.Events.OfType<WindTurned>());
        Assert.Equal([Werewolf, Weathervane, Seer], Enumerable.Range(0, 3).Select(game.RoleAt).ToArray());
    }

    [Fact]
    public void A_weathervane_in_the_center_still_gets_its_step_and_nothing_moves()
    {
        var game = Deal(Werewolf, Seer, Villager, Villager, Weathervane, Villager);
        game.SkipTo(Weathervane);
        Assert.All(Enumerable.Range(0, 3), s => Assert.True(game.GetPrompt(s)!.IsDecoy));
        game.FinishNight();
        Assert.Equal([Werewolf, Seer, Villager], Enumerable.Range(0, 3).Select(game.RoleAt).ToArray());
    }

    [Fact]
    public void The_wind_decides_who_is_the_werewolf_at_dawn()
    {
        // P0 Werewolf; the wind passes the Werewolf card to P2. Voting out P0 now kills a Villager.
        var game = Deal(Werewolf, Weathervane, Villager, Villager, Seer, Villager, Gravedigger);
        game.SkipTo(Weathervane);
        game.Ok(new TurnWind(1, Clockwise: true));
        var o = game.Vote(V(3), V(0), V(0), V(0));
        Assert.Equal([0], o.Dead);
        Assert.Equal(Werewolf, o.FinalPlayerRoles[2]);
        Assert.Equal([Team.Wolves], o.WinningTeams);
    }

    [Fact]
    public void Bonds_ride_the_wind_with_their_cards()
    {
        // The Matchmaker (P0) binds P1 and P2; the wind (P3) moves those cards to P2 and P4.
        var game = Deal(Matchmaker, Werewolf, Villager, Weathervane, Villager, Seer, Villager, Hunter);
        game.SkipTo(Matchmaker);
        game.Ok(new ChoosePlayers(0, [1, 2]));
        game.SkipTo(Weathervane);
        game.Ok(new TurnWind(3, Clockwise: true));
        var o = game.Vote(V(2), V(2), V(1), V(2), V(2));
        Assert.Equal([2, 4], o.Dead); // P2 holds the Werewolf card; P4 holds its bound partner
        Assert.Equal([Team.Village], o.WinningTeams);
    }

    [Fact]
    public void A_mimic_weathervane_turns_the_wind_after_the_original()
    {
        // P0 Mimic copies the Weathervane (P1); both turn the wind clockwise, the original first.
        var game = Deal(Mimic, Weathervane, Werewolf, Villager, Seer, Villager, Villager, Hunter);
        game.Ok(new ChoosePlayers(0, [1]));
        game.SkipTo(Weathervane);
        Assert.True(game.GetPrompt(0)!.IsDecoy);
        game.Ok(new TurnWind(1, Clockwise: true)); // others of P1: 0, 2, 3, 4 → Seer, Mimic, Werewolf, Villager
        Assert.Equal(Weathervane, game.GetPrompt(0)!.ActingAs);
        game.Ok(new TurnWind(0, Clockwise: true)); // others of P0: 1, 2, 3, 4 → Villager, Weathervane, Mimic, Werewolf
        Assert.Equal([Seer, Villager, Weathervane, Weathervane, Werewolf],
            Enumerable.Range(0, 5).Select(game.RoleAt).ToArray());
    }

    [Fact]
    public void Review_frames_follow_the_wind()
    {
        var game = Deal(Werewolf, Weathervane, Seer, Villager, Hunter, Villager, Villager, Gravedigger);
        game.SkipTo(Weathervane);
        game.Ok(new TurnWind(1, Clockwise: true));
        game.Vote(NoOne, NoOne, NoOne, NoOne, NoOne);
        var frame = Review.NightFrames(game).Single(f => f.Event is WindTurned);
        Assert.Equal([4, 1, 0, 2, 3], frame.Players.Select(c => c.Id).ToArray());
    }
}
