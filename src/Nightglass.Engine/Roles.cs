namespace Nightglass.Engine;

public enum RoleId
{
    Mimic,
    Werewolf,
    Henchman,
    Sibling,
    Seer,
    Gravedigger,
    Pickpocket,
    Meddler,
    Sleepwalker,
    NightWatch,
    Hunter,
    Jester,
    Villager,
}

public enum Team
{
    Village,
    Wolves,
    Solo,
}

/// <summary>Static description of a role: rules text for the role panels plus the data the engine needs.</summary>
public sealed record RoleDefinition(
    RoleId Id,
    string Name,
    Team Team,
    int? WakeOrder,
    int MaxCopies,
    bool MovesCards,
    string Summary,
    string Rules,
    string WinCondition);

public static class Roles
{
    public static readonly IReadOnlyList<RoleDefinition> All =
    [
        new(RoleId.Mimic, "Mimic", Team.Village, 0, 1, false,
            "Copy another player's role.",
            "Wakes first. Look at another player's card: you become that role. You join its team and take its night action " +
            "in its normal slot. If the copied role has no night action, you do nothing more. Whoever ends the night holding " +
            "the Mimic card is the copied role.",
            "Same as the role you copied."),
        new(RoleId.Werewolf, "Werewolf", Team.Wolves, 1, 2, false,
            "See the other Werewolves.",
            "Wake with the other Werewolves and see who they are. If you wake alone, you may look at one center card.",
            "Wolves win if a player is a Werewolf and no Werewolf dies."),
        new(RoleId.Henchman, "Henchman", Team.Wolves, 2, 1, false,
            "See the Werewolves; they don't see you.",
            "See which players woke as Werewolves. They don't learn who you are. You may die without the wolves losing.",
            "Win with the wolves. If no player is a Werewolf, you win if someone other than a Henchman dies."),
        new(RoleId.Sibling, "Sibling", Team.Village, 3, 2, false,
            "See the other Sibling.",
            "Wake and see the other Sibling. If you wake alone, the other Sibling card is in the center.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies."),
        new(RoleId.Seer, "Seer", Team.Village, 4, 1, false,
            "Look at one other player's card.",
            "You may look at one other player's card.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies."),
        new(RoleId.Gravedigger, "Gravedigger", Team.Village, 5, 1, false,
            "Look at two center cards.",
            "You may look at two of the center cards.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies."),
        new(RoleId.Pickpocket, "Pickpocket", Team.Village, 6, 1, true,
            "Look at a card, then choose whether to take it.",
            "You may look at another player's card, then choose whether to swap it with yours. If you swap, you are now the " +
            "role you saw (and on its team); they get your card.",
            "Depends on the card you end with."),
        new(RoleId.Meddler, "Meddler", Team.Village, 7, 1, true,
            "Swap two other players' cards.",
            "You may swap the cards of two other players without looking at them.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies."),
        new(RoleId.Sleepwalker, "Sleepwalker", Team.Village, 8, 1, true,
            "Your card swaps with a random player's.",
            "Your card is swapped with a random other player's card. You don't learn whose, or what you are now.",
            "Depends on the card you end with."),
        new(RoleId.NightWatch, "Night Watch", Team.Village, 9, 1, false,
            "Last to wake: look at any one card.",
            "Wake last. You may look at any one player's card, including your own, after every swap has happened.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies."),
        new(RoleId.Hunter, "Hunter", Team.Village, null, 1, false,
            "If you die, your vote target dies too.",
            "No night action. If you die, the player you voted for also dies.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies."),
        new(RoleId.Jester, "Jester", Team.Solo, null, 1, false,
            "You win only if you die.",
            "No night action. Your only goal is to get voted out. Your death does not stop the wolves from winning.",
            "Win if you die."),
        new(RoleId.Villager, "Villager", Team.Village, null, 3, false,
            "No ability.",
            "No night action.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies."),
    ];

    private static readonly Dictionary<RoleId, RoleDefinition> ById = All.ToDictionary(r => r.Id);

    public static RoleDefinition Get(RoleId id) => ById[id];
}
