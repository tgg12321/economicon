// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the check job must keep saying about the controlled runs of the sample
/// (work/m4-control-screenshots/goal.md, *Done when*: live control and both capture modes proven on three
/// systems). The run that matters is the one a run of CI drives, and a step that quietly stopped running, or
/// drove one variant only, or compared neither picture, or uploaded nothing a failure could be read from,
/// would leave every job green with nothing driven. Which machines carry the references is
/// <c>ci-machines.ps1</c>'s, held in CiMachinesTests; here the steps are held to that flag rather than to any
/// machine named by hand.
/// </summary>
public class SampleControlStepsTests
{
    private const string ControlScript = "sample-control.ps1";
    private const string ComparisonScript = "sample-comparison.ps1";

    // The machine's own name in the matrix: system and architecture, the two the run's file names carry.
    private const string Trail = "${{ matrix.trail }}";

    // Set on the machines whose reference pictures are committed, and on no other (ci-machines.ps1).
    private const string OnlyWhereReferencesLive = "matrix.captures";

    private static readonly string[] Variants = ["base", "modded"];

    // The two words the comparison finds each picture of the held frame by: the window frame and the scene's
    // own view, both held to the one reference committed for this machine and variant.
    private static readonly string[] Builds = ["control", "controlview"];

    // Each variant is driven by a step of its own, so a failed base run still leaves the modded one to run:
    // one step doing both would stop at the first and say nothing about the second.
    [Test]
    public void CheckJob_DrivesBothSampleVariants_EachInAStepOfItsOwn()
    {
        var driving = ControlSteps();

        Assert.Multiple(() =>
        {
            Assert.That(driving, Has.Length.EqualTo(2));
            Assert.That(driving.Select(step => WordAfter(step, "-Variant")), Is.EquivalentTo(Variants));
        });
    }

    // Without this every control step is skipped the moment anything before it failed, and a platform where
    // live control is broken would report nothing at all rather than a red step.
    [Test]
    public void CheckJob_DrivesEachVariant_WhateverTheStepsBeforeItDid()
    {
        var unconditioned = ControlSteps()
            .Concat(ControlComparisonSteps())
            .Concat(UploadSteps())
            .Where(step => !step.Contains("!cancelled()", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unconditioned, Is.Empty);
    }

    // The machines with reference pictures are the machines that drive a run, because the pictures a client
    // takes are compared with them. A step naming a system itself would drift from that list.
    [Test]
    public void CheckJob_DrivesOnTheMachinesThatHaveReferencePictures_AndNamesNoSystemItself()
    {
        var steps = ControlSteps().Concat(ControlComparisonSteps()).Concat(UploadSteps()).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.All.Contains(OnlyWhereReferencesLive));
            Assert.That(steps, Is.All.Not.Contains("matrix.os =="));
        });
    }

    // The helper stops a stuck run itself, but only once it is serving: a step bound of its own is what ends
    // a run that never got that far, instead of holding the job to its 90-minute limit.
    [Test]
    public void CheckJob_BoundsEveryControlStep()
    {
        var unbounded = ControlSteps()
            .Concat(ControlComparisonSteps())
            .Where(step => !step.Contains("timeout-minutes:", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unbounded, Is.Empty);
    }

    // The step is the script's exit code or it is nothing: a run ending in a pipe reports the last command's
    // code, so a controlled run that did not hold would leave the step green with its problems unread.
    [Test]
    public void CheckJob_PipesNothingOutOfAControlledRun()
    {
        var piped = ControlSteps()
            .Concat(ControlComparisonSteps())
            .Where(step => step.Contains('|', StringComparison.Ordinal))
            .ToArray();

        Assert.That(piped, Is.Empty);
    }

    // Both ways of picturing a frame are held to the same committed reference, one comparison step each: a
    // run that pictured the window and never the view, or the other way about, proves one mode only.
    [TestCase("base")]
    [TestCase("modded")]
    public void CheckJob_ComparesBothPicturesOfAVariant_WithTheReferenceCommittedForThisMachine(string variant)
    {
        var comparing = ControlComparisonSteps()
            .Where(step => string.Equals(WordAfter(step, "-Variant"), variant, StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(comparing.Select(step => WordAfter(step, "-Build")), Is.EquivalentTo(Builds));

            // The helper finds this machine's references itself; a step passing a folder of its own could
            // hold a machine to pictures from anywhere.
            Assert.That(comparing, Is.All.Not.Contains("-References"));
        });
    }

    // Each comparison reads the pictures its own job just drove out, from the folder the control steps wrote
    // them to, so no download and no later step can stand in for the run this job did.
    [Test]
    public void CheckJob_ComparesThePicturesThisRunDroveOut()
    {
        var droveInto = ControlSteps().Select(step => WordAfter(step, "-Into")).ToArray();
        var comparedFrom = ControlComparisonSteps().Select(step => WordAfter(step, "-Captures")).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(droveInto.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(1), "one folder");
            Assert.That(comparedFrom, Is.All.EqualTo(droveInto[0]));
        });
    }

    // The pictures, the report, every reply and both streams, under a name that says which machine and which
    // variant they came from. They upload after a failed run too, which is when they are worth having.
    [TestCase("base")]
    [TestCase("modded")]
    public void CheckJob_UploadsAControlledRun_UnderANameCarryingTheSystemArchitectureAndVariant(string variant)
    {
        var upload = UploadStepFor(variant);

        Assert.Multiple(() =>
        {
            Assert.That(upload, Does.Contain($"name: sample-{Trail}-control-{variant}"));
            Assert.That(upload, Does.Contain($"sample-{Trail}-control-{variant}."));
            Assert.That(upload, Does.Contain($"sample-{Trail}-controlview-{variant}."));

            // An upload that found nothing only warns by default, and a run that drove nothing out would say
            // so in a line nobody reads while the job went green.
            Assert.That(upload, Does.Contain("if-no-files-found: error"));
        });
    }

    // The comparison report, and the difference picture a failure leaves, are written beside the picture, so
    // the upload carries them: evidence that never left the runner explains nothing.
    [Test]
    public void CheckJob_ComparesBeforeItUploads_SoTheReportsLeaveWithThePictures()
    {
        var steps = CiWorkflow.StepsOfTheJob("check");
        var lastComparison = Array.FindLastIndex(
            steps,
            step => step.Contains(ComparisonScript, StringComparison.Ordinal)
                && step.Contains("-Build control", StringComparison.Ordinal));
        var firstUpload = Array.FindIndex(
            steps,
            step => step.Contains("upload-artifact", StringComparison.Ordinal)
                && step.Contains("name: sample-", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(lastComparison, Is.GreaterThan(-1), "a step comparing a controlled run's picture");
            Assert.That(firstUpload, Is.GreaterThan(-1), "a step uploading a capture");
            Assert.That(lastComparison, Is.LessThan(firstUpload));
        });
    }

    // The run folder is the run's own, outside the folder the pictures are uploaded from: a run writes a
    // picture per request there, and an upload of all of them would bury the two that are compared.
    [Test]
    public void CheckJob_ServesEachControlledRunOutOfAFolderOfItsOwn()
    {
        var folders = ControlSteps().Select(step => WordAfter(step, "-RunFolder")).ToArray();
        var droveInto = ControlSteps().Select(step => WordAfter(step, "-Into")).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(folders.Distinct(StringComparer.Ordinal), Has.Exactly(2).Items, "one folder per variant");
            Assert.That(folders, Is.All.Not.EqualTo(droveInto[0]));
        });
    }

    /// <summary>The steps of the check job that drive a controlled run of the sample.</summary>
    /// <remarks>
    /// Asserted here rather than left to the test that counts them: every test below reads these steps, and
    /// a job with none of them would pass most of them having driven nothing.
    /// </remarks>
    private static string[] ControlSteps()
    {
        string[] driving =
        [
            .. CiWorkflow.StepsOfTheJob("check")
                .Where(step => step.Contains(ControlScript, StringComparison.Ordinal)),
        ];

        Assert.That(driving, Is.Not.Empty, "steps driving a controlled run of the sample");
        return driving;
    }

    /// <summary>The comparisons of a controlled run's pictures: the ones that name a build.</summary>
    private static string[] ControlComparisonSteps()
    {
        string[] comparing =
        [
            .. CiWorkflow.StepsOfTheJob("check")
                .Where(step => step.Contains(ComparisonScript, StringComparison.Ordinal))
                .Where(step => step.Contains("-Build", StringComparison.Ordinal)),
        ];

        Assert.That(comparing, Is.Not.Empty, "steps comparing a controlled run's pictures");
        return comparing;
    }

    private static string[] UploadSteps() =>
    [
        .. CiWorkflow.StepsOfTheJob("check")
            .Where(step => step.Contains("upload-artifact", StringComparison.Ordinal))
            .Where(step => step.Contains($"name: sample-{Trail}-control-", StringComparison.Ordinal)),
    ];

    private static string UploadStepFor(string variant)
    {
        var uploads = UploadSteps()
            .Where(step => step.Contains($"name: sample-{Trail}-control-{variant}", StringComparison.Ordinal))
            .ToArray();

        Assert.That(uploads, Has.Length.EqualTo(1), $"one step uploading the {variant} controlled run");
        return uploads[0];
    }

    private static string WordAfter(string step, string argument)
    {
        var words = step.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var named = Array.IndexOf(words, argument);
        Assert.That(named, Is.InRange(0, words.Length - 2), $"{argument} in '{step}'");
        return words[named + 1];
    }
}
