using System.Reflection;

namespace Nightglass.Server;

public static class AppVersion
{
    /// <summary>"1.2.3" in a release build, "0.0.0-dev" locally (build metadata like the commit hash is dropped).</summary>
    public static string Current { get; } =
        (typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];
}
