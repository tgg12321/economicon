// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The step of <c>.github/workflows/ci.yml</c> that drives every screen and development tool by widget ID
/// (<c>.github/ui-acceptance.ps1</c>), read as text against the machines the workflow chooses. The milestone
/// is accepted on that run holding on Windows x64, Linux x64 and macOS ARM64 (work/m5-acceptance/goal.md,
/// <i>Done when</i>, "End to end by widget ID"), which no one CI run shows: a step quietly removed, left
/// running on fewer machines, or left uploading nothing would take the item with it.
/// </summary>
public class UiAcceptanceJobTests
{
    /// <summary>The job the step belongs to, which is the one that builds and runs both samples.</summary>
    private const string Job = "check";

    /// <summary>The step itself and the upload beside it, by the names the workflow gives them.</summary>
    private const string TheDrivenRun = "Drive every screen and development tool by widget ID";
    private const string TheUpload = "Upload what the driven run of every screen and tool kept";

    /// <summary>The script the step runs, which is the acceptance itself.</summary>
    private const string Script = "ui-acceptance.ps1";

    /// <summary>What the step is guarded by: the machines that render the samples at all.</summary>
    private const string OnMachinesThatRender = "if: ${{ matrix.captures && !cancelled() }}";

    /// <summary>The three systems the milestone is accepted on, as the workflow's machines are named.</summary>
    private static readonly string[] TheThreeSystems = ["windows-x64", "linux-x64", "macos-arm64"];

    [Test]
    public void CheckJob_RunsTheDrivenRunOfEveryScreenAndTool_OnTheMachinesThatRenderTheSamples()
    {
        var step = CiWorkflow.StepsOfTheJob(Job).SingleOrDefault(line => line.Contains(Script, StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(step, Is.Not.Null, $"one step of the {Job} job running {Script}");
            Assert.That(step, Does.Contain($"- name: {TheDrivenRun}"));
            Assert.That(step, Does.Contain(OnMachinesThatRender), "the machines that render the samples");
            Assert.That(step, Does.Contain("timeout-minutes:"), "a stuck run fails the job rather than hanging it");
            Assert.That(step, Does.Contain("SampleScreen.Run.dll").And.Contain("SampleScene.Run.dll"));
            Assert.That(step, Does.Contain("econ.dll"), "the client that ships, not a test harness");
        });
    }

    /// <summary>
    /// And that those machines are the three systems the item is accepted on. A full run is the nightly one:
    /// hosted Macs are few, so macOS joins the gate every night rather than on every push
    /// (.github/ci-machines.ps1, owner, 2026-12-22).
    /// </summary>
    [Test]
    public async Task TheMachinesThatRenderTheSamples_AreTheThreeSystemsTheItemIsAcceptedOn()
    {
        var trails = await CiMachines.TrailsThatCaptureAsync();

        Assert.That(trails, Is.EquivalentTo(TheThreeSystems));
    }

    /// <summary>
    /// What a failure on a machine the owner does not have is read from: every reply, every tree and both
    /// streams of all three runs, in an artifact named for the system they came from. The upload's own
    /// default only warns when it found nothing, which would leave the item answered by a run whose evidence
    /// nobody has.
    /// </summary>
    [Test]
    public void CheckJob_UploadsWhatEachSystemsDrivenRunKept_AndIsRedWhenNoneArrived()
    {
        var upload = CiWorkflow.StepNamed(TheUpload);

        Assert.Multiple(() =>
        {
            Assert.That(upload, Is.Not.Null, $"a workflow step named '{TheUpload}'");
            Assert.That(upload, Does.Contain("actions/upload-artifact@"));
            Assert.That(upload, Does.Contain(OnMachinesThatRender));
            Assert.That(
                upload,
                Does.Contain("name: ui-acceptance-${{ matrix.trail }}"),
                "one artifact per system, named for the system it came from");
            Assert.That(upload, Does.Contain("ui-${{ matrix.trail }}-*"), "the files the script names for it");
            Assert.That(upload, Does.Contain("if-no-files-found: error"));
        });
    }
}
