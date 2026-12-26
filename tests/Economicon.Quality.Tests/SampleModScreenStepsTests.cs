// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the job that builds the sample mod must keep saying about the screen that mod brings
/// (work/m6-sample-mod/goal.md, <i>Screen</i>): it builds both halves out of the packed packages, draws the
/// mod's own screen with both of its packs named on the line, holds that picture to this machine's committed
/// reference and uploads it either way. The case lives in this job and not beside the sample screen's own
/// five, because this is the job that has the packages a mod compiles against; the steps are held to the
/// same <c>captures</c> flag those five are, so no system is named by hand here either.
/// </summary>
public class SampleModScreenStepsTests
{
    private const string Job = "sample-mod";

    private const string BuildScript = "sample-mod-screen.ps1";
    private const string CaptureScript = "sample-screen-capture.ps1";
    private const string ComparisonScript = "sample-screen-comparison.ps1";

    /// <summary>The case this job draws, which is the sixth reference committed per machine.</summary>
    private const string TheCase = "codemod";

    /// <summary>The machine's own name in the matrix: system and architecture, which the files carry.</summary>
    private const string Trail = "${{ matrix.trail }}";

    // Set on the machines whose reference pictures are committed, and on no other (ci-machines.ps1).
    private const string OnlyWhereReferencesLive = "matrix.captures";

    // A build that stopped happening would leave the capture drawing the sample's own screen with no mod
    // loaded at all, which is a picture of the wrong thing rather than a failure.
    [Test]
    public void SampleModJob_BuildsBothHalvesOfTheMod_BeforeItDrawsTheScreenTheyBring()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);

        Assert.Multiple(() =>
        {
            Assert.That(StepsRunning(BuildScript), Has.Length.EqualTo(1));
            Assert.That(
                FirstIndexOf(steps, BuildScript),
                Is.LessThan(FirstIndexOf(steps, CaptureScript)),
                "the mod is built before its screen is drawn");
            Assert.That(
                FirstIndexOf(steps, CaptureScript),
                Is.LessThan(FirstIndexOf(steps, ComparisonScript)),
                "and drawn before it is compared");
        });
    }

    // The capture has to name both of the mod's packs: the one carrying the code its screen is bound to and
    // the one carrying the screen. A line that named one would draw a screen nothing fills, or no screen.
    [Test]
    public void SampleModJob_DrawsTheModsOwnScreen_WithBothOfItsPacksNamedOnTheLine()
    {
        var capture = StepsRunning(CaptureScript).Single();

        Assert.Multiple(() =>
        {
            Assert.That(CaseOf(capture), Is.EqualTo(TheCase));
            Assert.That(capture, Does.Contain("SampleCodeMod/bin/Debug/net10.0/pack"));
            Assert.That(capture, Does.Contain("SampleCodeMod.Screens/bin/Debug/net10.0/pack"));
        });
    }

    [Test]
    public void SampleModJob_HoldsThatPictureToThisMachinesOwnReference()
    {
        var comparison = StepsRunning(ComparisonScript).Single();

        Assert.Multiple(() =>
        {
            Assert.That(CaseOf(comparison), Is.EqualTo(TheCase));

            // No step names a references folder: the helper finds this machine's own, and a step that could
            // point it elsewhere could hold a Linux capture to the Windows picture and be green.
            Assert.That(comparison, Does.Not.Contain("-References"));
        });
    }

    // The machines with reference pictures are the machines that capture. A step naming a system itself would
    // drift from that list the moment a machine joined or left it.
    [Test]
    public void SampleModJob_DrawsTheModsScreenWhereTheReferencesLive_AndNamesNoSystemItself()
    {
        var steps = TheScreensSteps();

        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.Not.Empty);
            Assert.That(steps, Is.All.Contains(OnlyWhereReferencesLive));
            Assert.That(steps, Is.All.Not.Contains("matrix.os =="));
        });
    }

    // Without this the comparison and the upload are skipped the moment the capture failed, and the picture
    // a failure is read from would never leave the runner.
    [Test]
    public void SampleModJob_CapturesComparesAndUploads_WhateverTheStepBeforeDid()
    {
        var afterTheBuild = TheScreensSteps()
            .Where(step => !step.Contains(BuildScript, StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(afterTheBuild, Has.Length.EqualTo(2), "the capture and the comparison");
            Assert.That(afterTheBuild, Is.All.Contains("!cancelled()"));
            Assert.That(
                StepsRunning(CaptureScript).Single(),
                Does.Contain("timeout-minutes:"),
                "the helper stops a stuck sample itself, but only once it is running");
        });
    }

    // The step is the helper's exit code or it is nothing: a run ending in a pipe reports the last command's
    // code, so a capture or a comparison that did not hold would leave the step green with its problems
    // printed and unread.
    [Test]
    public void SampleModJob_PipesNothingOutOfTheBuildTheCaptureOrTheComparison()
    {
        var piped = TheScreensSteps()
            .Where(step => step.Contains('|', StringComparison.Ordinal))
            .ToArray();

        Assert.That(piped, Is.Empty);
    }

    // An upload that found nothing only warns by default, and a run that drew nothing would say so in a line
    // nobody reads while the job went green.
    [Test]
    public void SampleModJob_UploadsTheCapture_UnderANameCarryingTheMachineAndTheCase()
    {
        var upload = CiWorkflow.StepsOfTheJob(Job)
            .Where(step => step.Contains($"name: screen-{Trail}-{TheCase}", StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(upload, Has.Length.EqualTo(1), "one step uploading the capture");
            Assert.That(upload[0], Does.Contain($"screen-{Trail}-{TheCase}.*"), "the picture and its report");
            Assert.That(upload[0], Does.Contain("if-no-files-found: error"));
        });
    }

    private static string[] TheScreensSteps() =>
        [.. StepsRunning(BuildScript), .. StepsRunning(CaptureScript), .. StepsRunning(ComparisonScript)];

    private static string[] StepsRunning(string script) =>
    [
        .. CiWorkflow.StepsOfTheJob(Job).Where(step => step.Contains(script, StringComparison.Ordinal)),
    ];

    private static int FirstIndexOf(string[] steps, string script) =>
        Array.FindIndex(steps, step => step.Contains(script, StringComparison.Ordinal));

    /// <summary>The case one capture or comparison step asks the helper for.</summary>
    private static string CaseOf(string step)
    {
        var words = step.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
        var named = Array.IndexOf(words, "-Case");
        Assert.That(named, Is.InRange(0, words.Length - 2), $"-Case in '{step}'");
        return words[named + 1];
    }
}
