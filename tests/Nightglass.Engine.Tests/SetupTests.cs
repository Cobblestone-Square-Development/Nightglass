using static Nightglass.Engine.RoleId;

namespace Nightglass.Engine.Tests;

public class SetupTests
{
    [Fact]
    public void Every_preset_is_valid_and_warning_free()
    {
        foreach (var preset in Presets.Classic)
        {
            var issues = SetupRules.Validate(preset.Players, preset.Roster);
            Assert.True(issues.Count == 0, $"{preset.Name}: {string.Join("; ", issues.Select(i => i.Message))}");
        }
    }

    [Fact]
    public void Presets_cover_every_supported_player_count()
    {
        for (var n = SetupRules.MinPlayers; n <= SetupRules.MaxPlayers; n++)
            Assert.NotNull(Presets.ForPlayers(n));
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
}
