using Nightglass.Engine;

namespace Nightglass.Web.Services;

/// <summary>The roles that have an animated 3D model in wwwroot/models (built from art/). Others show their icon.</summary>
public static class RoleModels
{
    private static readonly HashSet<RoleId> Available = [RoleId.Werewolf, RoleId.Seer, RoleId.Villager];

    public static IReadOnlyCollection<RoleId> All => Available;

    public static bool Has(RoleId role) => Available.Contains(role);

    /// <summary>The model's path under wwwroot, e.g. "models/nightwatch.glb".</summary>
    public static string Path(RoleId role) => $"models/{role.ToString().ToLowerInvariant()}.glb";
}
