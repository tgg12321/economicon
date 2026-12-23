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
    // The last value is whether the machine captures the sample scene, which is the machines whose reference
    // pictures are committed and no others: Linux ARM64 is here for the x64/ARM64 comparison and has none
    // (work/m4-sample-ci/goal.md, *Done when*, "Six stored references and a stated comparison rule").
    private static readonly string[] BranchMachines =
    [
        "windows-latest windows-x64 Engine true .github/gate-rest.slnf",
        "ubuntu-latest linux-x64 Engine true .github/gate-rest.slnf",
        "ubuntu-24.04-arm linux-arm64 Engine false .github/gate-rest.slnf",
    ];

    private static readonly string[] MainMachines =
        [.. BranchMachines, "macos-latest macos-arm64 All true .github/macos-gate.slnf"];

    // The three systems the goal's comparisons are asked for, and the three whose references are committed
    // (work/m4-sample-ci/goal.md, *Done when*, "Every push renders and checks both variants on all three
    // systems"). The capture and comparison steps run wherever this flag is set and name no system
    // themselves, so a Mac that stopped capturing would leave its job green having drawn nothing.
    private static readonly string[] TrailsThatCapture = ["windows-x64", "linux-x64", "macos-arm64"];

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
        var chosen = await CiMachines.ChooseAsync(gitRef, eventName);

        AssertChosen(chosen, BranchMachines, trails: "4", codeTrails: "3");
    }

    [TestCase("refs/heads/main", "push")]
    [TestCase("refs/heads/main", "schedule")]
    [TestCase("refs/heads/goal/some-goal", "workflow_dispatch")]
    public async Task CiMachines_OnMainOrStartedByHand_HaveTheMacToo_RunningBothHalvesOfTheGate(string gitRef, string eventName)
    {
        var chosen = await CiMachines.ChooseAsync(gitRef, eventName);

        AssertChosen(chosen, MainMachines, trails: "5", codeTrails: "4");
    }

    [Test]
    public async Task CiMachines_ThatCaptureTheSampleScene_AreWindowsLinuxX64AndTheMac()
    {
        var capturing = await CiMachines.TrailsThatCaptureAsync();

        Assert.That(capturing, Is.EqualTo(TrailsThatCapture));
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
        var chosen = await CiMachines.ChooseAsync("refs/heads/main", "push");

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

    private static void AssertChosen(
        Dictionary<string, string> chosen, string[] machines, string trails, string codeTrails)
    {
        var systems = machines.Select(machine => machine.Split(' ')[0]);
        Assert.Multiple(() =>
        {
            Assert.That(Machines(chosen["check"]), Is.EqualTo(machines));
            Assert.That(Machines(chosen["parts"]), Is.EqualTo(PartMachines));
            Assert.That(Values(JsonNode.Parse(chosen["systems"])!.AsArray()), Is.EqualTo(systems));
            Assert.That(chosen["trails"], Is.EqualTo(trails));

            // One file per machine here and none from the native build: it refuses a pack that carries code,
            // so counting it would wait for a file nobody writes.
            Assert.That(chosen["codetrails"], Is.EqualTo(codeTrails));
        });
    }

    /// <summary>Each machine as its values in the order the script writes them.</summary>
    private static IEnumerable<string> Machines(string json) =>
        JsonNode.Parse(json)!.AsArray()
            .Select(machine => string.Join(' ', Values(machine!.AsObject().Select(value => value.Value))));

    // As JSON writes each value, so a machine's flags read the same way as its names.
    private static IEnumerable<string> Values(IEnumerable<JsonNode?> nodes) => nodes.Select(node => node!.ToString());
}
