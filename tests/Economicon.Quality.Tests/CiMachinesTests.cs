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
        "windows-latest windows-x64 Engine true",
        "ubuntu-latest linux-x64 Engine true",
        "ubuntu-24.04-arm linux-arm64 Engine false",
    ];

    private static readonly string[] MainMachines =
        [.. BranchMachines, "macos-latest macos-arm64 All true .github/macos-gate.slnf"];

    // The three systems the goal's comparisons are asked for, and the three whose references are committed
    // (work/m4-sample-ci/goal.md, *Done when*, "Every push renders and checks both variants on all three
    // systems"). The capture and comparison steps run wherever this flag is set and name no system
    // themselves, so a Mac that stopped capturing would leave its job green having drawn nothing.
    private static readonly string[] TrailsThatCapture = ["windows-x64", "linux-x64", "macos-arm64"];

    [TestCase("refs/heads/goal/some-goal", "push")]
    [TestCase("refs/pull/12/merge", "pull_request")]
    [TestCase("refs/heads/goal/main", "push")]
    public async Task CiMachines_OnABranch_AreWindowsAndBothLinuxProcessors(string gitRef, string eventName)
    {
        var chosen = await CiMachines.ChooseAsync(gitRef, eventName);

        AssertChosen(chosen, BranchMachines, trails: "4");
    }

    [TestCase("refs/heads/main", "push")]
    [TestCase("refs/heads/main", "schedule")]
    [TestCase("refs/heads/goal/some-goal", "workflow_dispatch")]
    public async Task CiMachines_OnMainOrStartedByHand_HaveTheMacToo_RunningBothHalvesOfTheGate(string gitRef, string eventName)
    {
        var chosen = await CiMachines.ChooseAsync(gitRef, eventName);

        AssertChosen(chosen, MainMachines, trails: "5");
    }

    [Test]
    public async Task CiMachines_ThatCaptureTheSampleScene_AreWindowsLinuxX64AndTheMac()
    {
        var capturing = await CiMachines.TrailsThatCaptureAsync();

        Assert.That(capturing, Is.EqualTo(TrailsThatCapture));
    }

    private static void AssertChosen(Dictionary<string, string> chosen, string[] machines, string trails)
    {
        var systems = machines.Select(machine => machine.Split(' ')[0]);
        Assert.Multiple(() =>
        {
            Assert.That(Machines(chosen["check"]), Is.EqualTo(machines));
            Assert.That(Values(JsonNode.Parse(chosen["systems"])!.AsArray()), Is.EqualTo(systems));
            Assert.That(chosen["trails"], Is.EqualTo(trails));
        });
    }

    /// <summary>Each machine as its values in the order the script writes them.</summary>
    private static IEnumerable<string> Machines(string json) =>
        JsonNode.Parse(json)!.AsArray()
            .Select(machine => string.Join(' ', Values(machine!.AsObject().Select(value => value.Value))));

    // As JSON writes each value, so a machine's flags read the same way as its names.
    private static IEnumerable<string> Values(IEnumerable<JsonNode?> nodes) => nodes.Select(node => node!.ToString());
}
