using System.Reflection;

namespace Nightglass.Web.Services;

public static class AppVersion
{
    /// <summary>"1.2.3" in a release build, "0.0.0-dev" locally.</summary>
    public static string Current { get; } =
        (typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];
}
