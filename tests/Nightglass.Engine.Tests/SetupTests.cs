using static Nightglass.Engine.RoleId;

namespace Nightglass.Engine.Tests;

public class SetupTests
{
    [Fact]
    public void Every_preset_is_valid_and_warning_free()
    {
        foreach (var family in Presets.Families)
        foreach (var preset in family.ByPlayers)
        {
            var issues = SetupRules.Validate(preset.Players, preset.Roster);
            Assert.True(issues.Count == 0, $"{preset.Name}: {string.Join("; ", issues.Select(i => i.Message))}");
        }
    }

    [Fact]
    public void Presets_cover_every_supported_player_count()
    {
        foreach (var family in Presets.Families)
            for (var n = SetupRules.MinPlayers; n <= SetupRules.MaxPlayers; n++)
                Assert.Equal($"{family.Name} {n}", family.For(n)?.Name);
    }

    [Fact]
    public void Preset_families_are_offered_gentlest_first_with_classic_as_the_default()
    {
        Assert.Equal(["classic", "moonrise", "witching-hour"], Presets.Families.Select(f => f.Id));
        Assert.Same(Presets.ClassicFamily, Presets.Family(Presets.DefaultId));
        Assert.Equal(Presets.ClassicFamily.For(7), Presets.ForPlayers(7));
        Assert.Null(Presets.Family("nope"));
    }

    [Fact]
    public void Moonrise_rosters()
    {
        Assert.Equal([Werewolf, Werewolf, Seer, Pickpocket, Meddler, Sleepwalker], Presets.Moonrise.For(3)!.Roster);
        Assert.Equal([Werewolf, Werewolf, Seer, Pickpocket, Meddler, Sleepwalker, NightWatch, Henchman, Jester, Spy],
            Presets.Moonrise.For(7)!.Roster);
        Assert.Equal(
            [Werewolf, Werewolf, Seer, Pickpocket, Meddler, Sleepwalker, NightWatch, Henchman, Jester, Spy, Hunter,
             Protector, Mimic, Matchmaker, Gravedigger],
            Presets.Moonrise.For(12)!.Roster);
        Assert.DoesNotContain(Villager, Presets.Moonrise.ByPlayers.SelectMany(p => p.Roster));
    }

    [Fact]
    public void Witching_hour_rosters()
    {
        Assert.Equal([Werewolf, Werewolf, Spy, Pickpocket, Meddler, Sleepwalker], Presets.WitchingHour.For(3)!.Roster);
        Assert.Equal(
            [Werewolf, Werewolf, Spy, Pickpocket, Meddler, Sleepwalker, Jester, ApprenticeJester, WolfShaman, Matchmaker],
            Presets.WitchingHour.For(7)!.Roster);
        Assert.Equal(
            [Werewolf, Werewolf, Spy, Pickpocket, Meddler, Sleepwalker, Jester, ApprenticeJester, WolfShaman, Matchmaker,
             Hunter, Mimic, Protector, Seer, NightWatch],
            Presets.WitchingHour.For(12)!.Roster);
        Assert.All(Presets.WitchingHour.ByPlayers, p => Assert.Contains(Spy, p.Roster));
    }

    [Fact]
    public void Preset_games_play_to_the_end()
    {
        foreach (var family in Presets.Families)
        foreach (var preset in family.ByPlayers)
            for (ulong seed = 0; seed < 20; seed++)
            {
                var names = Enumerable.Range(0, preset.Players).Select(i => $"P{i}").ToArray();
                var game = RandomBot.PlayRandomGame(new GameSetup(names, preset.Roster), seed, seed + 3);
                Assert.Equal(Phase.Ended, game.Phase);
            }
    }

    [Fact]
    public void Roster_must_be_players_plus_three()
    {
        var issues = SetupRules.Validate(3, [Werewolf, Werewolf, Seer, Villager, Villager]);
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Error && i.Message.Contains("exactly 6"));
    }

    [Fact]
    public void Copy_limits_are_enforced()
    {
        Assert.False(SetupRules.IsValid(3, [Seer, Seer, Werewolf, Villager, Villager, Villager]));
        Assert.False(SetupRules.IsValid(4, [Werewolf, Werewolf, Werewolf, Villager, Villager, Villager, Seer]));
    }

    [Fact]
    public void Player_count_limits()
    {
        Assert.False(SetupRules.IsValid(2, [Werewolf, Seer, Villager, Villager, Meddler]));
    }

    [Fact]
    public void Warnings_do_not_block()
    {
        RoleId[] roster = [Sibling, Seer, Villager, Villager, Villager, Meddler];
        var issues = SetupRules.Validate(3, roster);
        Assert.Contains(issues, i => i.Message.Contains("No Werewolves"));
        Assert.Contains(issues, i => i.Message.Contains("one Sibling"));
        Assert.True(SetupRules.IsValid(3, roster));
    }

    [Fact]
    public void Invalid_setup_cannot_start_a_game()
    {
        Assert.Throws<ArgumentException>(() =>
            Game.Create(new GameSetup(["a", "b", "c"], [Werewolf, Seer]), 1));
    }

    [Fact]
    public void Every_role_has_rules_text()
    {
        Assert.Equal(Enum.GetValues<RoleId>().Length, Roles.All.Count);
        Assert.All(Roles.All, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Summary));
            Assert.False(string.IsNullOrWhiteSpace(r.Rules));
            Assert.False(string.IsNullOrWhiteSpace(r.WinCondition));
        });
    }

    [Fact]
    public void Every_role_with_a_night_step_has_a_prompt_shape()
    {
        foreach (var role in Roles.All)
            Assert.True((role.WakeOrder is not null) == (role.Night is not null), $"{role.Name}: night step and prompt disagree");
    }
}
