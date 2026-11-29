using static Nightglass.Engine.RoleId;
using static Nightglass.Engine.Tests.TestKit;

namespace Nightglass.Engine.Tests;

public class NightTests
{
    [Fact]
    public void Night_plan_follows_wake_order_and_includes_roles_in_the_center()
    {
        var game = Deal(Villager, Meddler, Seer, NightWatch, Werewolf, Werewolf);
        Assert.Equal([Werewolf, Seer, Meddler, NightWatch], game.NightPlan);
        Assert.Equal(Werewolf, game.CurrentStepRole);
    }

    [Fact]
    public void A_role_in_the_center_still_gets_its_step()
    {
        var game = Deal(Villager, Villager, Villager, Hunter, Jester, Werewolf);
        Assert.Equal(Werewolf, game.CurrentStepRole);
        Assert.True(game.IsStepComplete); // nobody to wait for; the server still holds the step open
        game.Ok(new AdvanceNight());
        Assert.Equal(Phase.Day, game.Phase);
    }

    [Fact]
    public void Werewolves_see_each_other_and_must_acknowledge()
    {
        var game = Deal(Werewolf, Villager, Werewolf, Seer, Villager, Villager);
        var woke = game.Events.OfType<WerewolvesWoke>().ToList();
        Assert.Equal([2], woke.Single(w => w.Seat == 0).OtherWolves);
        Assert.Equal([0], woke.Single(w => w.Seat == 2).OtherWolves);

        // Paired wolves get the same screen as a lone wolf (pick a center card), but it reveals nothing.
        var prompt = game.GetPrompt(0)!;
        Assert.Equal((PromptKind.ChooseCenter, 1, true), (prompt.Kind, prompt.Count, prompt.Blind));
        Assert.Equal(game.GetPrompt(1)!.Kind, prompt.Kind); // the decoy has the same shape
        Assert.Contains("skipped", game.Rejects(new Pass(0)));
        game.Rejects(new Acknowledge(0));
        game.Rejects(new AdvanceNight());
        Assert.Empty(game.Ok(new ChooseCenter(0, [1])).OfType<CardViewed>());
        game.Ok(new ChooseCenter(2, [0]));
        game.Ok(new AdvanceNight());
        Assert.Equal(Seer, game.CurrentStepRole);
    }

    [Fact]
    public void Lone_werewolf_may_look_at_one_center_card()
    {
        var game = Deal(Werewolf, Villager, Seer, Villager, Werewolf, Meddler);
        var prompt = game.GetPrompt(0)!;
        Assert.Equal(PromptKind.ChooseCenter, prompt.Kind);
        Assert.Equal(1, prompt.Count);
        Assert.True(prompt.CanPass);
        Assert.False(prompt.Blind);

        var viewed = game.Ok(new ChooseCenter(0, [2])).Single<CardViewed>();
        Assert.Equal(Meddler, viewed.Seen);
        Assert.Equal(SlotRef.Center(2), viewed.Slot);
    }

    [Fact]
    public void Non_actors_get_decoy_prompts_of_the_same_shape()
    {
        var game = Deal(Werewolf, Villager, Seer, Villager, Werewolf, Meddler);
        var decoy = game.GetPrompt(1)!;
        Assert.True(decoy.IsDecoy);
        Assert.Equal(PromptKind.ChooseCenter, decoy.Kind);
        Assert.Contains("not your turn", game.Rejects(new ChooseCenter(1, [0])));
    }

    [Fact]
    public void Henchman_sees_wolves_but_wolves_do_not_see_henchman()
    {
        var game = Deal(Werewolf, Henchman, Werewolf, Villager, Seer, Villager);
        Assert.All(game.Events.OfType<WerewolvesWoke>(), w => Assert.DoesNotContain(1, w.OtherWolves));
        game.SkipTo(Henchman);
        Assert.Equal([0, 2], game.Events.Single<HenchmanSawWolves>().Wolves);
    }

    [Fact]
    public void Siblings_see_each_other()
    {
        var game = Deal(Sibling, Villager, Sibling, Werewolf, Seer, Villager);
        game.SkipTo(Sibling);
        var woke = game.Events.OfType<SiblingsWoke>().ToList();
        Assert.Equal([2], woke.Single(w => w.Seat == 0).OtherSiblings);
        Assert.Equal([0], woke.Single(w => w.Seat == 2).OtherSiblings);
    }

    [Fact]
    public void Seer_looks_at_another_player_but_not_self()
    {
        var game = Deal(Seer, Werewolf, Villager, Villager, Villager, Meddler);
        game.SkipTo(Seer);
        game.Rejects(new ChoosePlayers(0, [0]));
        Assert.Equal(Werewolf, game.Ok(new ChoosePlayers(0, [1])).Single<CardViewed>().Seen);
    }

    [Fact]
    public void Gravedigger_looks_at_two_distinct_center_cards()
    {
        var game = Deal(Gravedigger, Werewolf, Villager, Seer, Meddler, Villager);
        game.SkipTo(Gravedigger);
        game.Rejects(new ChooseCenter(0, [1, 1]));
        game.Rejects(new ChooseCenter(0, [0, 3]));
        var seen = game.Ok(new ChooseCenter(0, [0, 1])).OfType<CardViewed>().Select(v => v.Seen);
        Assert.Equal([Seer, Meddler], seen);
    }

    [Fact]
    public void Pickpocket_looks_then_chooses_to_swap()
    {
        var game = Deal(Pickpocket, Werewolf, Villager, Villager, Villager, Seer);
        game.SkipTo(Pickpocket);
        game.Ok(new ChoosePlayers(0, [1]));
        var prompt = game.GetPrompt(0)!;
        Assert.Equal(PromptKind.PickpocketDecide, prompt.Kind);
        Assert.Equal(1, prompt.PickpocketTarget);
        Assert.Equal(Werewolf, prompt.PickpocketSeen);

        game.Ok(new PickpocketDecide(0, Swap: true));
        Assert.Equal(Werewolf, game.RoleAt(0));
        Assert.Equal(Pickpocket, game.RoleAt(1));
    }

    [Fact]
    public void Pickpocket_may_keep_their_card()
    {
        var game = Deal(Pickpocket, Werewolf, Villager, Villager, Villager, Seer);
        game.SkipTo(Pickpocket);
        game.Ok(new ChoosePlayers(0, [1]));
        game.Ok(new PickpocketDecide(0, Swap: false));
        Assert.Equal(Pickpocket, game.RoleAt(0));
        Assert.True(game.IsStepComplete);
    }

    [Fact]
    public void Forcing_a_pickpocket_mid_decision_means_no_swap()
    {
        var game = Deal(Pickpocket, Werewolf, Villager, Villager, Villager, Seer);
        game.SkipTo(Pickpocket);
        game.Ok(new ChoosePlayers(0, [1]));
        game.Ok(new ForceAdvanceNight());
        Assert.Equal(Pickpocket, game.RoleAt(0));
    }

    [Fact]
    public void Meddler_swaps_two_other_players_without_looking()
    {
        var game = Deal(Meddler, Werewolf, Seer, Villager, Villager, Villager);
        game.SkipTo(Meddler);
        game.Rejects(new ChoosePlayers(0, [0, 1]));
        game.Rejects(new ChoosePlayers(0, [1, 1]));
        var events = game.Ok(new ChoosePlayers(0, [1, 2]));
        Assert.Empty(events.OfType<CardViewed>());
        Assert.Equal(Seer, game.RoleAt(1));
        Assert.Equal(Werewolf, game.RoleAt(2));
    }

    [Fact]
    public void Sleepwalker_swaps_with_a_random_player_and_does_not_learn_who()
    {
        var game = Deal(Sleepwalker, Werewolf, Seer, Villager, Villager, Villager);
        game.SkipTo(Sleepwalker);
        game.Ok(new Acknowledge(0));
        Assert.NotEqual(Sleepwalker, game.RoleAt(0));
        var swap = game.Events.Single<CardsSwapped>();
        Assert.Equal(VisibilityKind.Hidden, swap.Visibility.Kind);
        Assert.Contains(game.VisibleEvents(0), e => e is Sleepwalked);
        Assert.DoesNotContain(game.VisibleEvents(0), e => e is CardsSwapped);
    }

    [Fact]
    public void Night_watch_wakes_last_and_sees_the_card_after_swaps()
    {
        var game = Deal(NightWatch, Werewolf, Meddler, Villager, Villager, Villager);
        game.SkipTo(Meddler);
        game.Ok(new ChoosePlayers(2, [0, 1]));
        game.Ok(new AdvanceNight());
        Assert.Equal(NightWatch, game.CurrentStepRole);
        // Night Watch is now at seat 1 but acts as Night Watch (ability comes from the starting card).
        var seen = game.Ok(new ChoosePlayers(0, [0])).Single<CardViewed>();
        Assert.Equal(Werewolf, seen.Seen);
    }

    [Fact]
    public void Ability_comes_from_starting_card_even_after_being_swapped()
    {
        var game = Deal(Seer, Pickpocket, Werewolf, Villager, Villager, Villager);
        game.SkipTo(Seer);
        game.Ok(new ChoosePlayers(0, [2]));
        game.Ok(new AdvanceNight());
        game.Ok(new ChoosePlayers(1, [0]));
        game.Ok(new PickpocketDecide(1, true));
        Assert.Equal(Pickpocket, game.RoleAt(0));
        Assert.Equal(Seer, game.RoleAt(1));
    }

    [Fact]
    public void Night_ends_in_day()
    {
        var game = Deal(Seer, Werewolf, Villager, Villager, Villager, Meddler);
        game.FinishNight();
        Assert.Equal(Phase.Day, game.Phase);
        Assert.Null(game.GetPrompt(0));
        Assert.Contains(game.Events, e => e is DayStarted);
    }
}
