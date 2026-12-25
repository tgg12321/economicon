// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the check job must keep saying about the sample screen's captures and their comparisons
/// (work/m5-sample-screen/goal.md, T7). The capture that matters is the one a run of CI does, and a step
/// that quietly stopped running, or ran only one size case, or let a failing helper leave the step green,
/// or uploaded nothing a failure could be read from, would leave every job green with nothing compared.
/// Which machines carry the captures is <c>ci-machines.ps1</c>'s, held in CiMachinesTests; here the steps
/// are held to that flag rather than to any machine named by hand.
/// </summary>
public class SampleScreenCaptureStepsTests
{
    private const string CaptureScript = "sample-screen-capture.ps1";
    private const string ComparisonScript = "sample-screen-comparison.ps1";

    // The machine's own name in the matrix: system and architecture, the two the capture's file names carry.
    private const string Trail = "${{ matrix.trail }}";

    // Set on the machines whose reference pictures are committed, and on no other (ci-machines.ps1).
    private const string OnlyWhereReferencesLive = "matrix.captures";

    /// <summary>The goal's five cases, which are the five references committed per machine.</summary>
    private static readonly string[] Cases = ["fullhd", "quadhd", "ultrahd", "playerscaled", "modded"];

    // Each case is captured by a step of its own, so a failed full-HD capture still leaves the other four
    // to run: one step doing all five would stop at the first and say nothing about the rest.
    [Test]
    public void CheckJob_CapturesEverySizeCaseOfTheScreen_EachInAStepOfItsOwn()
    {
        var capturing = StepsRunning(CaptureScript);

        Assert.Multiple(() =>
        {
            Assert.That(capturing, Has.Length.EqualTo(Cases.Length));
            Assert.That(capturing.Select(CaseOf), Is.EquivalentTo(Cases));
        });
    }

    // And compared, one step per case, for the same reason: a case whose picture moved must be named by the
    // step that found it.
    [Test]
    public void CheckJob_ComparesEverySizeCaseOfTheScreen_EachInAStepOfItsOwn()
    {
        var comparing = StepsRunning(ComparisonScript);

        Assert.Multiple(() =>
        {
            Assert.That(comparing, Has.Length.EqualTo(Cases.Length));
            Assert.That(comparing.Select(CaseOf), Is.EquivalentTo(Cases));
        });
    }

    // Without this every step is skipped the moment anything before it failed, and four cases would be
    // hidden by the first one failing - exactly what a step per case is for.
    [Test]
    public void CheckJob_CapturesAndComparesEveryCase_WhateverTheStepsBeforeItDid()
    {
        var unconditioned = ScreenSteps()
            .Where(step => !step.Contains("!cancelled()", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unconditioned, Is.Empty);
    }

    // The machines with reference pictures are the machines that capture. A step naming a system itself would
    // drift from that list the moment a machine joined or left it.
    [Test]
    public void CheckJob_CapturesTheScreenOnTheMachinesThatHaveReferencePictures_AndNamesNoSystemItself()
    {
        var steps = ScreenSteps().Concat(UploadSteps()).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.All.Contains(OnlyWhereReferencesLive));
            Assert.That(steps, Is.All.Not.Contains("matrix.os =="));
        });
    }

    // The helper stops a stuck sample itself, but only once it is running: a step bound of its own is what
    // ends a run that never got that far, instead of holding the job to its 90-minute limit.
    [Test]
    public void CheckJob_BoundsEveryScreenCaptureAndComparisonStep()
    {
        var unbounded = ScreenSteps()
            .Where(step => !step.Contains("timeout-minutes:", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unbounded, Is.Empty);
    }

    // The step is the helper's exit code or it is nothing: a run ending in a pipe reports the last command's
    // code, so a capture or a comparison that did not hold would leave the step green with its problems
    // printed and unread. This is the acceptance item's "fails on the program's own exit code".
    [Test]
    public void CheckJob_PipesNothingOutOfAScreenCaptureOrComparison()
    {
        var piped = ScreenSteps()
            .Where(step => step.Contains('|', StringComparison.Ordinal))
            .ToArray();

        Assert.That(piped, Is.Empty);
    }

    // No step names a references folder: the helper finds this machine's own, and a step that could point it
    // elsewhere could hold a Linux capture to the Windows pictures and be green on a screen nobody drew.
    [Test]
    public void CheckJob_NamesNoScreenReferenceFolderOfItsOwn()
    {
        var pointed = StepsRunning(ComparisonScript)
            .Where(step => step.Contains("-References", StringComparison.Ordinal))
            .ToArray();

        Assert.That(pointed, Is.Empty);
    }

    // The comparison reads the capture this run took, out of the folder the capture step wrote it to: a
    // comparison pointed at another folder would hold a picture no step of this run drew.
    [Test]
    public void CheckJob_ComparesTheScreenCapturesThisRunTook()
    {
        var captured = FoldersAfter(StepsRunning(CaptureScript), "-Into");
        var compared = FoldersAfter(StepsRunning(ComparisonScript), "-Captures");

        Assert.Multiple(() =>
        {
            Assert.That(captured.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(1));
            Assert.That(compared, Is.EquivalentTo(captured));
        });
    }

    // Every capture before every comparison, and every comparison before the uploads, so a difference
    // picture and a comparison report leave with the capture they belong to.
    [Test]
    public void CheckJob_CapturesThenComparesThenUploads()
    {
        var steps = CiWorkflow.StepsOfTheJob("check");

        Assert.Multiple(() =>
        {
            Assert.That(
                LastIndexOf(steps, CaptureScript),
                Is.LessThan(FirstIndexOf(steps, ComparisonScript)),
                "a comparison runs before the last capture");
            Assert.That(
                LastIndexOf(steps, ComparisonScript),
                Is.LessThan(FirstUploadIndex(steps)),
                "a capture is uploaded before the last comparison wrote its report beside it");
        });
    }

    // The picture, the report beside it, both streams and the comparison, under a name that says which
    // machine and which case they came from, so the downloads of several machines sit in one place and tell
    // each other apart. They upload after a failed capture too, which is when they are worth having.
    [TestCase("fullhd")]
    [TestCase("quadhd")]
    [TestCase("ultrahd")]
    [TestCase("playerscaled")]
    [TestCase("modded")]
    public void CheckJob_UploadsAScreenCapture_UnderANameCarryingTheSystemArchitectureAndCase(string sizeCase)
    {
        var upload = UploadStepFor(sizeCase);

        Assert.Multiple(() =>
        {
            Assert.That(upload, Does.Contain($"name: screen-{Trail}-{sizeCase}"));
            Assert.That(upload, Does.Contain($"screen-{Trail}-{sizeCase}."));
            Assert.That(upload, Does.Contain("!cancelled()"));
        });
    }

    // An upload that found nothing only warns by default, and a run that captured nothing would say so in a
    // line nobody reads while the job went green.
    [TestCase("fullhd")]
    [TestCase("quadhd")]
    [TestCase("ultrahd")]
    [TestCase("playerscaled")]
    [TestCase("modded")]
    public void CheckJob_IsRedWhenAScreenCaptureUploadFindsNothing(string sizeCase)
    {
        Assert.That(UploadStepFor(sizeCase), Does.Contain("if-no-files-found: error"));
    }

    private static string[] ScreenSteps() =>
        [.. StepsRunning(CaptureScript), .. StepsRunning(ComparisonScript)];

    private static string[] StepsRunning(string script) =>
    [
        .. CiWorkflow.StepsOfTheJob("check").Where(step => step.Contains(script, StringComparison.Ordinal)),
    ];

    // The screen's own capture uploads, which are the ones named for a size case: the driven control run
    // uploads under screen-<trail>-control and is T9's, not these steps'.
    private static string[] UploadSteps() =>
    [
        .. CiWorkflow.StepsOfTheJob("check")
            .Where(step => step.Contains("upload-artifact", StringComparison.Ordinal))
            .Where(step => Cases.Any(sizeCase =>
                step.Contains($"name: screen-{Trail}-{sizeCase}", StringComparison.Ordinal))),
    ];

    private static string UploadStepFor(string sizeCase)
    {
        var uploads = UploadSteps()
            .Where(step => step.Contains($"name: screen-{Trail}-{sizeCase}", StringComparison.Ordinal))
            .ToArray();

        Assert.That(uploads, Has.Length.EqualTo(1), $"one step uploading the {sizeCase} capture");
        return uploads[0];
    }

    private static int FirstIndexOf(string[] steps, string script) =>
        Array.FindIndex(steps, step => step.Contains(script, StringComparison.Ordinal));

    private static int LastIndexOf(string[] steps, string script) =>
        Array.FindLastIndex(steps, step => step.Contains(script, StringComparison.Ordinal));

    private static int FirstUploadIndex(string[] steps)
    {
        var uploads = UploadSteps();
        return Array.FindIndex(steps, step => uploads.Contains(step, StringComparer.Ordinal));
    }

    private static string[] FoldersAfter(string[] steps, string argument) =>
        [.. steps.Select(step => WordAfter(step, argument))];

    /// <summary>The size case one capture or comparison step asks the helper for.</summary>
    private static string CaseOf(string step) => WordAfter(step, "-Case");

    private static string WordAfter(string step, string argument)
    {
        var words = step.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
        var named = Array.IndexOf(words, argument);
        Assert.That(named, Is.InRange(0, words.Length - 2), $"{argument} in '{step}'");
        return words[named + 1];
    }
}
