// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The machines one run of the check workflow uses (<c>.github/ci-machines.ps1</c>), read by running the
/// script the way CI runs it rather than by repeating its list here.
/// </summary>
internal static class CiMachines
{
    /// <summary>Starting pwsh takes about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>What the script handed GitHub for one ref and event, by output name.</summary>
    internal static async Task<Dictionary<string, string>> ChooseAsync(string gitRef, string eventName)
    {
        using var folder = ScratchFolder.Create();
        var outputs = folder.PathOf("outputs.txt");
        var run = await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            "-NoProfile",
            "-File",
            Path.Combine(Worktree.Root, ".github", "ci-machines.ps1"),
            "-Ref",
            gitRef,
            "-EventName",
            eventName,
            "-Outputs",
            outputs);
        Assert.That(run.ExitCode, Is.Zero, run.Output);

        return (await File.ReadAllLinesAsync(outputs))
            .Select(line => line.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal);
    }

    /// <summary>
    /// The trail of every machine that renders the sample scene, taken from a full run: these are the
    /// machines whose reference pictures are committed, and a machine joining or leaving that list changes
    /// what the references have to cover.
    /// </summary>
    internal static async Task<string[]> TrailsThatCaptureAsync()
    {
        var chosen = await ChooseAsync("refs/heads/main", "push");

        return
        [
            .. JsonNode.Parse(chosen["check"])!.AsArray()
                .Where(machine => machine!["captures"]!.GetValue<bool>())
                .Select(machine => machine!["trail"]!.GetValue<string>()),
        ];
    }
}
