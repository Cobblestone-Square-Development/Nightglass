namespace Nightglass.Engine;

public enum PromptKind
{
    /// <summary>Nothing to do right now (e.g. waiting for the original role to finish before a Mimic acts).</summary>
    Wait,
    ChoosePlayers,
    ChooseCenter,
    PickpocketDecide,
    Acknowledge,
    /// <summary>Turn the wind clockwise or counter-clockwise (the Weathervane).</summary>
    ChooseDirection,
}

/// <summary>
/// What a phone should show during a night step. Every player gets a prompt with the same shape;
/// non-actors get <see cref="IsDecoy"/> = true, and the UI never sends their taps to the server.
/// <see cref="Blind"/> marks a real prompt whose choice reveals nothing (paired Werewolves tap a center card
/// only so their screen looks like a lone wolf's).
/// </summary>
public sealed record Prompt(
    PromptKind Kind,
    bool IsDecoy,
    RoleId StepRole,
    RoleId? ActingAs = null,
    int Count = 0,
    bool AllowSelf = false,
    bool CanPass = false,
    int? PickpocketTarget = null,
    RoleId? PickpocketSeen = null,
    bool Blind = false);
