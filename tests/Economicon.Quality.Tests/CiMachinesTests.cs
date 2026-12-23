// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Which machines a run of the check workflow uses (<c>.github/ci-machines.ps1</c>), run the way CI runs it. A
/// machine that quietly left the list would leave every remaining job green, so the lists are held here.
/// </summary>
[Category("Slow")]
public class CiMachinesTests
{
    /// <summary>Starting pwsh takes about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    private static readonly string[] BranchMachines =
    [
        "windows-latest windows-x64 Engine .github/gate-rest.slnf",
        "ubuntu-latest linux-x64 Engine .github/gate-rest.slnf",
        "ubuntu-24.04-arm linux-arm64 Engine .github/gate-rest.slnf",
    ];

    private static readonly string[] MainMachines =
        [.. BranchMachines, "macos-latest macos-arm64 All .github/macos-gate.slnf"];

    /// <summary>The machines that run what the check job of the same system leaves out, on every run.</summary>
    private static readonly string[] PartMachines =
    [
        "windows-latest .github/gate-cli.slnf",
        "windows-latest .github/gate-values.slnf",
        "ubuntu-latest .github/gate-cli.slnf",
        "ubuntu-latest .github/gate-values.slnf",
        "ubuntu-24.04-arm .github/gate-cli.slnf",
        "ubuntu-24.04-arm .github/gate-values.slnf",
    ];

    /// <summary>The three systems the engine is built and tested on (design section 5).</summary>
    private static readonly string[] EverySystem = ["windows-latest", "ubuntu-latest", "macos-latest"];

    [TestCase("refs/heads/goal/some-goal", "push")]
    [TestCase("refs/pull/12/merge", "pull_request")]
    [TestCase("refs/heads/goal/main", "push")]
    public async Task CiMachines_OnABranch_AreWindowsAndBothLinuxProcessors(string gitRef, string eventName)
    {
        var chosen = await ChooseAsync(gitRef, eventName);

        AssertChosen(chosen, BranchMachines, trails: "4");
    }

    [TestCase("refs/heads/main", "push")]
    [TestCase("refs/heads/main", "schedule")]
    [TestCase("refs/heads/goal/some-goal", "workflow_dispatch")]
    public async Task CiMachines_OnMainOrStartedByHand_HaveTheMacToo_RunningBothHalvesOfTheGate(string gitRef, string eventName)
    {
        var chosen = await ChooseAsync(gitRef, eventName);

        AssertChosen(chosen, MainMachines, trails: "5");
    }

    // The goal's own proof that a mod builds from the packages alone is a quality test
    // (ModOutsideTheRepositoryTests), and it has to run on all three systems: a mod's build reads paths,
    // restores from a folder feed and stamps a tier, and each of those is a place one system differs from
    // another. Windows and Linux x64 get the quality half from the job of its own; the Mac runs both halves
    // in its check job, which is the place this repo's CI gives the Mac - on main, every night and by hand -
    // and the Mac's gate solution keeps the quality test project (GateSolutionTests). A system dropped from
    // either list, or a Mac that stopped running both halves, fails here with every other job still green.
    [Test]
    public async Task CiMachines_AndTheQualityJob_BuildAModOutsideTheRepositoryOnEverySystem()
    {
        var chosen = await ChooseAsync("refs/heads/main", "push");

        var bothHalves = Machines(chosen["check"])
            .Select(machine => machine.Split(' '))
            .Where(machine => string.Equals(machine[2], "All", StringComparison.Ordinal))
            .Select(machine => machine[0]);

        Assert.That(bothHalves.Concat(SystemsOfTheQualityJob()), Is.EquivalentTo(EverySystem));
    }

    /// <summary>The systems the workflow's quality job runs the quality half on, as its matrix names them.</summary>
    private static string[] SystemsOfTheQualityJob()
    {
        var job = CiWorkflow.JobNamed("quality");
        Assert.That(job, Is.Not.Null, "a workflow job named 'quality'");
        Assert.That(job, Does.Contain("tests: Quality"), "the quality job runs the quality half");

        var matrix = job[job.IndexOf("os: [", StringComparison.Ordinal)..];
        return matrix["os: [".Length..matrix.IndexOf(']', StringComparison.Ordinal)]
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }

    private static void AssertChosen(Dictionary<string, string> chosen, string[] machines, string trails)
    {
        var systems = machines.Select(machine => machine.Split(' ')[0]);
        Assert.Multiple(() =>
        {
            Assert.That(Machines(chosen["check"]), Is.EqualTo(machines));
            Assert.That(Machines(chosen["parts"]), Is.EqualTo(PartMachines));
            Assert.That(Values(JsonNode.Parse(chosen["systems"])!.AsArray()), Is.EqualTo(systems));
            Assert.That(chosen["trails"], Is.EqualTo(trails));
        });
    }

    /// <summary>Each machine as its values in the order the script writes them.</summary>
    private static IEnumerable<string> Machines(string json) =>
        JsonNode.Parse(json)!.AsArray()
            .Select(machine => string.Join(' ', Values(machine!.AsObject().Select(value => value.Value))));

    private static IEnumerable<string> Values(IEnumerable<JsonNode?> nodes) => nodes.Select(node => node!.GetValue<string>());

    /// <summary>What the script handed GitHub, by output name.</summary>
    private static async Task<Dictionary<string, string>> ChooseAsync(string gitRef, string eventName)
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
}
