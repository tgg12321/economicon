// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The environment a player's machine has and a developer's does not: no .NET SDK anywhere on the path and
/// no DOTNET_ROOT, so a program started in it runs on the runtime inside its own folder or not at all. It is
/// what the release job's own step does to the path it hands every step after it
/// (<c>.github/workflows/ci.yml</c>, and <c>.github/release-start.ps1</c> refuses a run without it).
/// </summary>
internal static class WithoutAnSdk
{
    /// <summary>
    /// This machine's environment with every folder a dotnet was found in taken out of the path, and
    /// <paramref name="also"/> set over the result.
    /// </summary>
    public static Dictionary<string, string> OnThePath(params (string Name, string Value)[] also)
    {
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(folder => !HoldsADotnet(folder));
        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PATH"] = string.Join(Path.PathSeparator, folders),
            ["DOTNET_ROOT"] = string.Empty,
        };

        foreach (var (name, value) in also)
        {
            environment[name] = value;
        }

        return environment;
    }

    private static bool HoldsADotnet(string folder) =>
        File.Exists(Path.Combine(folder, "dotnet")) || File.Exists(Path.Combine(folder, "dotnet.exe"));
}
