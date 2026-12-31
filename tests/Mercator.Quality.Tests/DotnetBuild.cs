// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Mercator.Quality.Tests;

/// <summary>
/// Runs <c>dotnet build</c> on a project or a solution, as a developer or CI would, and reports what it
/// printed. <c>arguments</c> are passed on as typed, for the configuration and any property. It runs when its
/// turn comes (<see cref="BuildTurns"/>), and its time starts then.
/// </summary>
internal static partial class DotnetBuild
{
    /// <summary>The most helper programs one build may start, on a machine with that many processors.</summary>
    public const int MostHelpers = 8;

    private const int MatchTimeoutMilliseconds = 1000;

    /// <summary>
    /// What holds a build to <see cref="MostHelpers"/>. dotnet tells MSBuild to start one per processor, and the
    /// builds these tests run side by side then took the whole of a PC's memory, which ends test programs with
    /// nothing said. On the command line, because dotnet's own number wins over a response file's.
    /// </summary>
    public static string AtMostTheHelpersAllowed { get; } =
        FormattableString.Invariant($"-maxcpucount:{Math.Min(MostHelpers, Environment.ProcessorCount)}");

    public static async Task<BuildResult> RunAsync(
        string projectFile, TimeSpan timeout, params string[] arguments)
    {
        using var turn = await BuildTurns.ForABuild.TakeAsync();
        var build = await Command.RunAsync(
            Path.GetDirectoryName(projectFile) ?? "",
            timeout,
            "dotnet", ["build", projectFile, AtMostTheHelpersAllowed, "--nologo", "--verbosity:quiet", .. arguments]);
        return new BuildResult(build.ExitCode, ErrorsIn(build.Output), build.Output);
    }

    // The console logger prints each error when it happens and again in its summary: one error per distinct line.
    private static BuildError[] ErrorsIn(string output) =>
        [.. output.Split('\n')
            .Select(line => line.Trim())
            .Distinct(StringComparer.Ordinal)
            .Select(line => ErrorLine().Match(line))
            .Where(match => match.Success)
            .Select(match => new BuildError(match.Groups["code"].Value, match.Groups["message"].Value))];

    // MSBuild's diagnostic format: "Origin : Subcategory Category Code : Text".
    [GeneratedRegex(@": error (?<code>\S+): (?<message>.*)$", RegexOptions.ExplicitCapture, MatchTimeoutMilliseconds)]
    private static partial Regex ErrorLine();
}
