using System.Reflection;

namespace Nightglass.Contracts;

/// <summary>The app version, shared by the server (/health) and the client (home screen).</summary>
public static class AppVersion
{
    /// <summary>"1.2.3" in a release build, "0.0.0-dev" locally (build metadata like the commit hash is dropped).</summary>
    public static string Current { get; } =
        (typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];
}
