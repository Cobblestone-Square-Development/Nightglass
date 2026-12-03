using Nightglass.Engine;

namespace Nightglass.Web.Services;

/// <summary>Each role's picture for its card, in wwwroot/cards (cut from the cast sheets in art/turnarounds/): the
/// character from the front, on a clear background, centred on its head.</summary>
public static class CardArt
{
    /// <summary>The picture's path under wwwroot, e.g. "cards/nightwatch.webp". A role with more than one look (the
    /// Villager) uses the same look for a seat as its 3D model does (<see cref="RoleModels.Path"/>).</summary>
    public static string Path(RoleId role, int seat = 0)
    {
        var look = Math.Abs(seat) % RoleModels.LookCount(role);
        return $"cards/{role.ToString().ToLowerInvariant()}{(look == 0 ? "" : $"-{look + 1}")}.webp";
    }

    /// <summary>Every picture for a role, one per look.</summary>
    public static IEnumerable<string> Paths(RoleId role) =>
        Enumerable.Range(0, RoleModels.LookCount(role)).Select(k => Path(role, k));
}
