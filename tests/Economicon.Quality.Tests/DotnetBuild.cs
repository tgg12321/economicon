// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Economicon.Quality.Tests;

/// <summary>Runs <c>dotnet build</c> on a project, as a developer or CI would, and reports what it printed.</summary>
internal static partial class DotnetBuild
{
    private const int MatchTimeoutMilliseconds = 1000;

    public static async Task<BuildResult> RunAsync(string projectFile)
    {
        using var process = Process.Start(StartInfoFor(projectFile))
            ?? throw new InvalidOperationException("dotnet did not start.");
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();
        var output = await standardOutput + await standardError;
        return new BuildResult(process.ExitCode, ErrorsIn(output), output);
    }

    private static ProcessStartInfo StartInfoFor(string projectFile)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(projectFile),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("build");
        startInfo.ArgumentList.Add(projectFile);
        startInfo.ArgumentList.Add("--nologo");
        startInfo.ArgumentList.Add("--verbosity:quiet");

        // Error codes are never translated, but the text the tests read after them is.
        startInfo.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        return startInfo;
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
