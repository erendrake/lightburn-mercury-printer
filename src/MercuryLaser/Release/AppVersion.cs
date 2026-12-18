using System.Reflection;

namespace MercuryLaser.Release;

/// <summary>
/// The version a person sees: in the window's title, in the activity log and from
/// "mercury --version". GitVersion works the number out for a release; a build on
/// someone's own machine says 0.0.0-dev (Directory.Build.props).
/// </summary>
public static class AppVersion
{
    private const string UnknownBuild = "0.0.0-dev";

    /// <summary>The version of the program an assembly belongs to.</summary>
    public static string Of(Assembly assembly) =>
        Display(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <summary>The part before the "+": the build stamps the commit after it, which nobody reads out over the phone.</summary>
    public static string Display(string? informationalVersion)
    {
        string version = (informationalVersion ?? "").Split('+')[0].Trim();
        return version.Length > 0 ? version : UnknownBuild;
    }
}
