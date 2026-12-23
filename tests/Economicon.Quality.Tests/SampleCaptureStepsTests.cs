// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the check job must keep saying about the sample captures (work/m4-sample-ci/goal.md, *Done when*,
/// "Every push renders and checks both variants on all three systems" and "Artifacts explain a failure").
/// The capture that matters is the one a run of CI does, and a step that quietly stopped running, or ran
/// only one variant, or uploaded nothing a failure could be read from, would leave every job green with
/// nothing captured. Which machines carry the captures is <c>ci-machines.ps1</c>'s, held in CiMachinesTests;
/// here the steps are held to that flag rather than to any machine named by hand.
/// </summary>
public class SampleCaptureStepsTests
{
    private const string CaptureScript = "sample-capture.ps1";

    // The machine's own name in the matrix: system and architecture, the two the capture's file names carry.
    private const string Trail = "${{ matrix.trail }}";

    // Set on the machines whose reference pictures are committed, and on no other (ci-machines.ps1).
    private const string OnlyWhereReferencesLive = "matrix.captures";

    private static readonly string[] Variants = ["base", "modded"];

    // Each variant is captured by a step of its own, so a failed base capture still leaves the modded one to
    // run: one step doing both would stop at the first and say nothing about the second.
    [Test]
    public void CheckJob_CapturesBothSampleVariants_EachInAStepOfItsOwn()
    {
        var capturing = CaptureSteps();

        Assert.Multiple(() =>
        {
            Assert.That(capturing, Has.Length.EqualTo(2));
            Assert.That(capturing.Select(VariantOf), Is.EquivalentTo(Variants));
        });
    }

    // Without this every capture step is skipped the moment anything before it failed, and the modded capture
    // would be hidden by the base one failing - exactly what two steps are for.
    [Test]
    public void CheckJob_CapturesEachVariant_WhateverTheStepsBeforeItDid()
    {
        var unconditioned = CaptureSteps()
            .Where(step => !step.Contains("!cancelled()", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unconditioned, Is.Empty);
    }

    // The machines with reference pictures are the machines that capture. A step naming a system itself would
    // drift from that list the moment a machine joined or left it.
    [Test]
    public void CheckJob_CapturesOnTheMachinesThatHaveReferencePictures_AndNamesNoSystemItself()
    {
        var steps = CaptureSteps().Concat(UploadSteps()).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.All.Contains(OnlyWhereReferencesLive));
            Assert.That(steps, Is.All.Not.Contains("matrix.os =="));
        });
    }

    // The helper stops a stuck sample itself, but only once it is running: a step bound of its own is what
    // ends a run that never got that far, instead of holding the job to its 90-minute limit.
    [Test]
    public void CheckJob_BoundsEveryCaptureStep()
    {
        var unbounded = CaptureSteps()
            .Where(step => !step.Contains("timeout-minutes:", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unbounded, Is.Empty);
    }

    // The step is the script's exit code or it is nothing: a run ending in a pipe reports the last command's
    // code, so a capture that did not hold would leave the step green with its problems printed and unread.
    [Test]
    public void CheckJob_PipesNothingOutOfACapture()
    {
        var piped = CaptureSteps()
            .Where(step => step.Contains('|', StringComparison.Ordinal))
            .ToArray();

        Assert.That(piped, Is.Empty);
    }

    // The picture, the report beside it and both streams of the run, under a name that says which machine and
    // which variant they came from, so the downloads of several machines sit in one place and tell each other
    // apart. They upload after a failed capture too, which is when they are worth having.
    [TestCase("base")]
    [TestCase("modded")]
    public void CheckJob_UploadsACapture_UnderANameCarryingTheSystemArchitectureAndVariant(string variant)
    {
        var upload = UploadStepFor(variant);

        Assert.Multiple(() =>
        {
            Assert.That(upload, Does.Contain($"name: sample-{Trail}-{variant}"));
            Assert.That(upload, Does.Contain($"sample-{Trail}-{variant}."));
            Assert.That(upload, Does.Contain("!cancelled()"));
        });
    }

    // An upload that found nothing only warns by default, and a run that captured nothing would say so in a
    // line nobody reads while the job went green.
    [TestCase("base")]
    [TestCase("modded")]
    public void CheckJob_IsRedWhenACaptureUploadFindsNothing(string variant)
    {
        Assert.That(UploadStepFor(variant), Does.Contain("if-no-files-found: error"));
    }

    private static string[] CaptureSteps() =>
    [
        .. CiWorkflow.StepsOfTheJob("check").Where(step => step.Contains(CaptureScript, StringComparison.Ordinal)),
    ];

    private static string[] UploadSteps() =>
    [
        .. CiWorkflow.StepsOfTheJob("check")
            .Where(step => step.Contains("upload-artifact", StringComparison.Ordinal))
            .Where(step => step.Contains("name: sample-", StringComparison.Ordinal)),
    ];

    private static string UploadStepFor(string variant)
    {
        var uploads = UploadSteps()
            .Where(step => step.Contains($"name: sample-{Trail}-{variant}", StringComparison.Ordinal))
            .ToArray();

        Assert.That(uploads, Has.Length.EqualTo(1), $"one step uploading the {variant} capture");
        return uploads[0];
    }

    /// <summary>The variant one capture step asks the helper for.</summary>
    private static string VariantOf(string step)
    {
        var words = step.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var named = Array.IndexOf(words, "-Variant");
        Assert.That(named, Is.InRange(0, words.Length - 2), $"a variant in '{step}'");
        return words[named + 1];
    }
}
