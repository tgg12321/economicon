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
    /// The shell a test starts in this environment, by its full path. On Linux and macOS the folder a dotnet
    /// lives in (<c>/usr/bin</c>, <c>/usr/local/bin</c>) holds pwsh as well, so a test that asked for the
    /// name would have nothing left on the path to find; keeping that folder instead would leave the SDK
    /// within reach and make the whole environment a pretence.
    /// </summary>
    public static string Shell { get; } =
        FoundOnThePath(Environment.GetEnvironmentVariable("PATH") ?? string.Empty, "pwsh");

    /// <summary>
    /// Where <paramref name="program"/> is on <paramref name="path"/>, by its full path, as the operating
    /// system would find it.
    /// </summary>
    public static string FoundOnThePath(string path, string program)
    {
        var found = FoldersOf(path)
            .Select(folder => Path.Combine(folder, ThisMachine.ProgramNamed(program)))
            .FirstOrDefault(File.Exists);

        return found ?? throw new FileNotFoundException($"No {program} is on the path.", program);
    }

    /// <summary>
    /// This machine's environment with every folder a dotnet was found in taken out of the path, and
    /// <paramref name="also"/> set over the result.
    /// </summary>
    public static Dictionary<string, string> OnThePath(params (string Name, string Value)[] also)
    {
        var folders = FoldersOf(Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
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

    private static string[] FoldersOf(string path) =>
        path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

    private static bool HoldsADotnet(string folder) =>
        File.Exists(Path.Combine(folder, "dotnet")) || File.Exists(Path.Combine(folder, "dotnet.exe"));
}
