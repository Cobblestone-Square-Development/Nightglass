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
    Spy,
    WolfShaman,
    ApprenticeJester,
    Matchmaker,
    Protector,
}

public enum Team
{
    Village,
    Wolves,
    Solo,
}

/// <summary>
/// The shape of a role's night prompt: what the phone asks for, and whether the player may skip. Decoy prompts in the
/// same step use the same shape, so nobody can tell from a phone who is awake.
/// </summary>
public sealed record NightAction(PromptKind Kind, int Count = 0, bool AllowSelf = false, bool CanPass = false)
{
    public static readonly NightAction Acknowledge = new(PromptKind.Acknowledge);
    public static NightAction Players(int count, bool allowSelf = false, bool canPass = true) =>
        new(PromptKind.ChoosePlayers, count, allowSelf, canPass);
    public static NightAction Center(int count, bool canPass = true) => new(PromptKind.ChooseCenter, count, CanPass: canPass);
}

/// <summary>Static description of a role: rules text for the role panels plus the data the engine needs.</summary>
/// <param name="Night">The night prompt, for roles with their own night step.</param>
/// <param name="Plural">For roles that come in several copies: "Werewolves". They're "a Werewolf", not "the".</param>
public sealed record RoleDefinition(
    RoleId Id,
    string Name,
    Team Team,
    int? WakeOrder,
    int MaxCopies,
    bool MovesCards,
    string Summary,
    string Rules,
    string WinCondition,
    RoleId? WakesWith = null,
    NightAction? Night = null,
    string? Plural = null);

public static class Roles
{
    public static readonly IReadOnlyList<RoleDefinition> All =
    [
        new(RoleId.Mimic, "Mimic", Team.Village, 0, 1, false,
            "Copy another player's role.",
            "Wakes first. Look at another player's card: you become that role. You join its team and take its night action " +
            "in its normal slot. If the copied role has no night action, you do nothing more. Whoever ends the night holding " +
            "the Mimic card is the copied role.",
            "Same as the role you copied.",
            Night: NightAction.Players(1, canPass: false)),
        new(RoleId.Werewolf, "Werewolf", Team.Wolves, 1, 2, false,
            "See the other Werewolves.",
            "Wake with the other Werewolves and see who they are. A Spy wakes with you and looks just like a Werewolf. " +
            "If you wake alone, you may look at one center card.",
            "Wolves win if a player is a Werewolf and no Werewolf dies.",
            Night: NightAction.Center(1, canPass: false), Plural: "Werewolves"),
        new(RoleId.Henchman, "Henchman", Team.Wolves, 3, 1, false,
            "See the Werewolves; they don't see you.",
            "See which players woke as Werewolves (a Spy among them looks like one). They don't learn who you are. " +
            "You may die without the wolves losing.",
            "Win with the wolves. If no player is a Werewolf, you win if someone not on the wolf team dies.",
            Night: NightAction.Acknowledge),
        new(RoleId.Sibling, "Sibling", Team.Village, 5, 2, false,
            "See the other Sibling.",
            "Wake and see the other Sibling. If you wake alone, the other Sibling card is in the center.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies.",
            Night: NightAction.Acknowledge, Plural: "Siblings"),
        new(RoleId.Seer, "Seer", Team.Village, 7, 1, false,
            "Look at one other player's card.",
            "You may look at one other player's card.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies.",
            Night: NightAction.Players(1)),
        new(RoleId.Gravedigger, "Gravedigger", Team.Village, 8, 1, false,
            "Look at two center cards.",
            "You may look at two of the center cards.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies.",
            Night: NightAction.Center(2)),
        new(RoleId.Pickpocket, "Pickpocket", Team.Village, 9, 1, true,
            "Look at a card, then choose whether to take it.",
            "You may look at another player's card, then choose whether to swap it with yours. If you swap, you are now the " +
            "role you saw (and on its team); they get your card.",
            "Depends on the card you end with.",
            Night: NightAction.Players(1)),
        new(RoleId.Meddler, "Meddler", Team.Village, 10, 1, true,
            "Swap two other players' cards.",
            "You may swap the cards of two other players without looking at them.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies.",
            Night: NightAction.Players(2)),
        new(RoleId.Sleepwalker, "Sleepwalker", Team.Village, 11, 1, true,
            "Your card swaps with a random player's.",
            "Your card is swapped with a random other player's card. You don't learn whose, or what you are now.",
            "Depends on the card you end with.",
            Night: NightAction.Acknowledge),
        new(RoleId.NightWatch, "Night Watch", Team.Village, 12, 1, false,
            "Last to wake: look at any one card.",
            "Wake last. You may look at any one player's card, including your own, after every swap has happened.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies.",
            Night: NightAction.Players(1, allowSelf: true)),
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
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies.",
            Plural: "Villagers"),
        new(RoleId.Spy, "Spy", Team.Village, null, 1, false,
            "Wake with the Werewolves, who think you're one of them.",
            "Wake with the Werewolves and see who they are. They see you as one of their own, and so does the Henchman. " +
            "A Werewolf who wakes with only you isn't alone, so it can't look at a center card. If you wake and no " +
            "Werewolves are among the players, you learn that instead. Only the Wolf Shaman can tell you apart.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies.",
            WakesWith: RoleId.Werewolf),
        new(RoleId.WolfShaman, "Wolf Shaman", Team.Wolves, 2, 1, false,
            "See the Werewolves, and which of them is the Spy.",
            "Wake after the Werewolves and see everyone who woke with them, with the Spy picked out. Nobody learns who " +
            "you are. You may die without the wolves losing.",
            "Win with the wolves. If no player is a Werewolf, you win if someone not on the wolf team dies.",
            Night: NightAction.Acknowledge),
        new(RoleId.ApprenticeJester, "Apprentice Jester", Team.Solo, 4, 1, false,
            "See the Jester; win if they do.",
            "See who was dealt the Jester. They don't learn who you are. You win if a player holding the Jester dies. " +
            "If no player holds the Jester at the end, you are the Jester instead: you win if you die. " +
            "Your death does not stop the wolves from winning.",
            "Win if the Jester dies. If no player holds the Jester, win if you die.",
            Night: NightAction.Acknowledge),
        new(RoleId.Matchmaker, "Matchmaker", Team.Village, 6, 1, false,
            "Bind two cards: if one's holder dies, so does the other's.",
            "You may bind the cards of any two players, your own included. At dawn, if the player holding one bound card " +
            "dies, the player holding the other dies too. Only you know which cards are bound. The bond travels with " +
            "the cards, so if they're swapped later in the night, it binds their new holders.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies.",
            Night: NightAction.Players(2, allowSelf: true)),
        new(RoleId.Protector, "Protector", Team.Village, null, 1, false,
            "The player you vote for can't die.",
            "No night action. The player you vote for can't die this game: not from the vote, the Hunter or a bond. " +
            "Voting No one protects nobody.",
            "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies."),
    ];

    private static readonly Dictionary<RoleId, RoleDefinition> ById = All.ToDictionary(r => r.Id);

    public static RoleDefinition Get(RoleId id) => ById[id];

    /// <summary>The night step a role acts in: its own, the step it wakes with (the Spy), or null.</summary>
    public static RoleId? StepOf(RoleId id) => Get(id) switch
    {
        { WakesWith: { } with } => with,
        { WakeOrder: not null } => id,
        _ => null,
    };

    /// <summary>The night steps for a roster, in wake order. Built from the roster, not from who holds what.</summary>
    public static IReadOnlyList<RoleId> NightPlan(IEnumerable<RoleId> roster) =>
        roster.Distinct().Select(Get).Where(r => r.WakeOrder is not null).OrderBy(r => r.WakeOrder).Select(r => r.Id).ToArray();

    /// <summary>Sort key for showing roles in wake order: roles that wake with another sit just after it, the rest last.</summary>
    public static double SortKey(RoleId id) => Get(id) switch
    {
        { WakeOrder: { } order } => order,
        { WakesWith: { } with } => Get(with).WakeOrder!.Value + 0.5,
        _ => 99,
    };
}
