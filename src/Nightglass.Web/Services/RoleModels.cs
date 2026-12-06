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

    /// <summary>Roles whose character art (card picture and model) isn't made yet. They show their icon instead, on
    /// cards and at the table.</summary>
    public static readonly IReadOnlySet<RoleId> AwaitingArt = new HashSet<RoleId> { RoleId.Weathervane };

    /// <summary>Roles with more than one look: "villager.glb" (a girl), "villager-2.glb" (a bearded villager), and so
    /// on. A seat always gets the same look (see <see cref="Path"/>), so two Villagers at a table don't look alike.
    /// The table scene (scene/src/table.js, LOOKS) keeps the same list.</summary>
    private static readonly Dictionary<RoleId, int> Looks = new() { [RoleId.Villager] = 2 };

    public static IReadOnlyCollection<RoleId> All => Available;

    public static bool Has(RoleId role) => Available.Contains(role);

    /// <summary>How many looks a role's model has.</summary>
    public static int LookCount(RoleId role) => Looks.GetValueOrDefault(role, 1);

    /// <summary>The model's path under wwwroot, e.g. "models/nightwatch.glb". <paramref name="seat"/> picks one of
    /// the role's looks; the first look is "&lt;role&gt;.glb", the others "&lt;role&gt;-2.glb" and so on.</summary>
    public static string Path(RoleId role, int seat = 0)
    {
        var look = Math.Abs(seat) % LookCount(role);
        return $"models/{role.ToString().ToLowerInvariant()}{(look == 0 ? "" : $"-{look + 1}")}.glb";
    }

    /// <summary>Every model file for a role, one per look.</summary>
    public static IEnumerable<string> Paths(RoleId role) => Enumerable.Range(0, LookCount(role)).Select(k => Path(role, k));
}
