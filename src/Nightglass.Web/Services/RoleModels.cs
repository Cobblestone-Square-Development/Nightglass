using Nightglass.Engine;

namespace Nightglass.Web.Services;

/// <summary>The roles that have an animated 3D model in wwwroot/models (built from art/). Others show their icon.</summary>
public static class RoleModels
{
    // A new role is added here once art/roles has built its model; until then it shows its icon.
    private static readonly HashSet<RoleId> Available =
    [
        RoleId.Mimic, RoleId.Werewolf, RoleId.Henchman, RoleId.Sibling, RoleId.Seer, RoleId.Gravedigger,
        RoleId.Pickpocket, RoleId.Meddler, RoleId.Sleepwalker, RoleId.NightWatch, RoleId.Hunter, RoleId.Jester,
        RoleId.Villager, RoleId.Spy, RoleId.WolfShaman, RoleId.ApprenticeJester, RoleId.Matchmaker, RoleId.Protector,
    ];

    public static IReadOnlyCollection<RoleId> All => Available;

    public static bool Has(RoleId role) => Available.Contains(role);

    /// <summary>The model's path under wwwroot, e.g. "models/nightwatch.glb".</summary>
    public static string Path(RoleId role) => $"models/{role.ToString().ToLowerInvariant()}.glb";
}
