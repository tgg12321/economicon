// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Economicon.Quality.Tests;

/// <summary>Runs <c>dotnet build</c> on a project, as a developer or CI would, and reports what it printed.</summary>
internal static partial class DotnetBuild
{
    private const int MatchTimeoutMilliseconds = 1000;

    public static async Task<BuildResult> RunAsync(string projectFile, TimeSpan timeout)
    {
        using var process = Process.Start(StartInfoFor(projectFile))
            ?? throw new InvalidOperationException("dotnet did not start.");
        var printed = Task.WhenAll(process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync());
        try
        {
            // Reading ends when the last process holding the output has gone, which can be after dotnet
            // itself, so the timeout covers both.
            await Task.WhenAll(process.WaitForExitAsync(), printed).WaitAsync(timeout);
        }
        catch (TimeoutException stuck)
        {
            // The whole tree: dotnet build works through child processes that outlive it if only it is killed.
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"dotnet build {projectFile} was stopped after {timeout}.", stuck);
        }

        var output = string.Concat(await printed);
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

        // No shared compiler server and no reused MSBuild node: the build uses only processes it started, so
        // stopping its tree stops all of it and nothing that serves another build.
        startInfo.ArgumentList.Add("--disable-build-servers");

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
