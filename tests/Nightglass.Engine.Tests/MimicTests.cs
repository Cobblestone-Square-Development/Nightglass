using static Nightglass.Engine.RoleId;
using static Nightglass.Engine.Tests.TestKit;

namespace Nightglass.Engine.Tests;

public class MimicTests
{
    [Fact]
    public void Mimic_wakes_first_and_must_copy()
    {
        var game = Deal(Mimic, Seer, Werewolf, Villager, Villager, Villager);
        Assert.Equal(Mimic, game.CurrentStepRole);
        game.Rejects(new Pass(0));
        game.Rejects(new ChoosePlayers(0, [0]));
        var copied = game.Ok(new ChoosePlayers(0, [1])).Single<MimicCopied>();
        Assert.Equal(Seer, copied.Copied);
        Assert.Equal(Seer, game.RoleAt(0));
    }

    [Fact]
    public void Mimic_copying_seer_acts_in_the_seer_step_alongside_the_seer()
    {
        var game = Deal(Mimic, Seer, Werewolf, Villager, Villager, Villager);
        game.Ok(new ChoosePlayers(0, [1]));
        game.SkipTo(Seer);
        Assert.False(game.GetPrompt(0)!.IsDecoy);
        Assert.False(game.GetPrompt(1)!.IsDecoy);
        game.Ok(new ChoosePlayers(0, [2]));
        game.Ok(new ChoosePlayers(1, [2]));
        Assert.True(game.IsStepComplete);
    }

    [Fact]
    public void Mimic_werewolf_wakes_with_the_wolves_and_is_seen_by_henchman()
    {
        var game = Deal(Mimic, Werewolf, Henchman, Villager, Villager, Werewolf);
        game.Ok(new ChoosePlayers(0, [1]));
        game.SkipTo(Werewolf);
        var woke = game.Events.OfType<WerewolvesWoke>().ToList();
        Assert.Equal([1], woke.Single(w => w.Seat == 0).OtherWolves);
        Assert.Equal([0], woke.Single(w => w.Seat == 1).OtherWolves);
        Assert.Equal(PromptKind.Acknowledge, game.GetPrompt(0)!.Kind); // not alone, so no center peek
        game.SkipTo(Henchman);
        Assert.Equal([0, 1], game.Events.Single<HenchmanSawWolves>().Wolves);
    }

    [Fact]
    public void Mimic_copying_a_card_mover_acts_after_the_original()
    {
        // Seats: 0 Mimic, 1 Meddler, 2 Villager, 3 Werewolf, 4 Seer.
        var game = Deal(Mimic, Meddler, Villager, Werewolf, Seer, Villager, Villager, Werewolf);
        game.Ok(new ChoosePlayers(0, [1]));
        game.SkipTo(Meddler);
        Assert.True(game.GetPrompt(0)!.IsDecoy);
        game.Rejects(new ChoosePlayers(0, [2, 3]));

        game.Ok(new ChoosePlayers(1, [2, 3])); // 2 = Werewolf, 3 = Villager
        Assert.False(game.GetPrompt(0)!.IsDecoy);
        game.Ok(new ChoosePlayers(0, [3, 4])); // 3 = Seer, 4 = Villager
        Assert.Equal(Werewolf, game.RoleAt(2));
        Assert.Equal(Seer, game.RoleAt(3));
        Assert.Equal(Villager, game.RoleAt(4));
    }

    [Fact]
    public void Mimic_copying_a_role_with_no_night_action_does_nothing_more()
    {
        var game = Deal(Mimic, Jester, Werewolf, Villager, Seer, Villager);
        game.Ok(new ChoosePlayers(0, [1]));
        game.Ok(new AdvanceNight());
        Assert.True(game.GetPrompt(0)!.IsDecoy); // Werewolf step: Mimic is a Jester now
        var outcome = game.Vote(V(1), V(0), V(0));
        Assert.Contains(0, outcome.Dead);
        Assert.Contains(0, outcome.Winners); // a Jester-Mimic wins by dying
    }

    [Fact]
    public void Whoever_holds_the_mimic_card_at_the_end_is_the_copied_role()
    {
        var game = Deal(Mimic, Werewolf, Pickpocket, Villager, Villager, Villager);
        game.Ok(new ChoosePlayers(0, [1])); // Mimic becomes a Werewolf
        game.SkipTo(Pickpocket);
        game.Ok(new ChoosePlayers(2, [0]));
        Assert.Equal(Werewolf, game.GetPrompt(2)!.PickpocketSeen);
        game.Ok(new PickpocketDecide(2, true));
        Assert.Equal(Werewolf, game.RoleAt(2));
        Assert.Equal(Pickpocket, game.RoleAt(0));
    }

    [Fact]
    public void Skipped_mimic_stays_a_village_mimic()
    {
        var game = Deal(Mimic, Werewolf, Villager, Seer, Villager, Villager);
        game.Ok(new ForceAdvanceNight());
        Assert.Equal(Mimic, game.RoleAt(0));
        var outcome = game.Vote(V(1), V(0), V(1));
        Assert.Contains(0, outcome.Winners);
    }

    [Fact]
    public void Mimic_copying_sleepwalker_sleepwalks_after_the_original()
    {
        var game = Deal(Mimic, Sleepwalker, Werewolf, Villager, Seer, Villager);
        game.Ok(new ChoosePlayers(0, [1]));
        game.SkipTo(Sleepwalker);
        Assert.True(game.GetPrompt(0)!.IsDecoy);
        game.Ok(new Acknowledge(1));
        game.Ok(new Acknowledge(0));
        Assert.Equal(2, game.Events.OfType<Sleepwalked>().Count());
    }
}
