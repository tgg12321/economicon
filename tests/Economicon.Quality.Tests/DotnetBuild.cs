// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Economicon.Quality.Tests;

/// <summary>Runs <c>dotnet build</c> on a project, as a developer or CI would, and reports what it printed.</summary>
internal static partial class DotnetBuild
{
    private const int MatchTimeoutMilliseconds = 1000;

    public static async Task<BuildResult> RunAsync(string projectFile, TimeSpan timeout)
    {
        // --disable-build-servers: no shared compiler server and no reused MSBuild node. The build uses only
        // processes it started, so stopping it with its children stops all of it and nothing that serves
        // another build.
        var build = await Command.RunAsync(
            Path.GetDirectoryName(projectFile) ?? "",
            timeout,
            "dotnet", "build", projectFile, "--nologo", "--verbosity:quiet", "--disable-build-servers");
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
