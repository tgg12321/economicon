// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the check job must keep saying about the comparison of each capture with this machine's committed
/// reference (work/m4-sample-ci/goal.md, *Done when*, "Every push renders and checks both variants on all
/// three systems" and "CI reads committed references and never updates them"). A comparison step that
/// stopped running, that ran for one variant only, that was pointed at another folder of references, or
/// whose report never left the runner, would leave a changed picture green and unseen.
/// </summary>
public class SampleComparisonStepsTests
{
    private const string ComparisonScript = "sample-comparison.ps1";
    private const string CaptureScript = "sample-capture.ps1";

    // Set on the machines whose reference pictures are committed, and on no other (ci-machines.ps1).
    private const string OnlyWhereReferencesLive = "matrix.captures";

    private static readonly string[] Variants = ["base", "modded"];

    // One step per variant, as with the captures: a modded picture that no longer matches its reference must
    // be reported even when the base one failed first.
    [Test]
    public void CheckJob_ComparesBothSampleVariants_EachInAStepOfItsOwn()
    {
        var comparing = ComparisonSteps();

        Assert.Multiple(() =>
        {
            Assert.That(comparing, Has.Length.EqualTo(2));
            Assert.That(comparing.Select(VariantOf), Is.EquivalentTo(Variants));
        });
    }

    // Without this a comparison is skipped the moment anything before it failed, and the modded comparison
    // would be hidden by the base one being red - exactly what two steps are for.
    [Test]
    public void CheckJob_ComparesEachVariant_WhateverTheStepsBeforeItDid()
    {
        var unconditioned = ComparisonSteps()
            .Where(step => !step.Contains("!cancelled()", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unconditioned, Is.Empty);
    }

    // The machines with reference pictures are the machines that compare. A step naming a system itself would
    // drift from that list the moment a machine joined or left it.
    [Test]
    public void CheckJob_ComparesOnTheMachinesThatHaveReferencePictures_AndNamesNoSystemItself()
    {
        var comparing = ComparisonSteps();

        Assert.Multiple(() =>
        {
            Assert.That(comparing, Is.All.Contains(OnlyWhereReferencesLive));
            Assert.That(comparing, Is.All.Not.Contains("matrix.os =="));
        });
    }

    // A comparison of a 1440p picture is milliseconds; a step bound ends one that is not comparing at all
    // instead of holding the job to its 90-minute limit.
    [Test]
    public void CheckJob_BoundsEveryComparisonStep()
    {
        var unbounded = ComparisonSteps()
            .Where(step => !step.Contains("timeout-minutes:", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unbounded, Is.Empty);
    }

    // The step is the script's exit code or it is nothing: a run ending in a pipe reports the last command's
    // code, so a picture that no longer matches its reference would leave the step green.
    [Test]
    public void CheckJob_PipesNothingOutOfAComparison()
    {
        var piped = ComparisonSteps()
            .Where(step => step.Contains('|', StringComparison.Ordinal))
            .ToArray();

        Assert.That(piped, Is.Empty);
    }

    // The committed references and no others: the helper reads the folder in the checkout by itself, and a
    // job that passed one of its own could compare a machine against pictures from anywhere.
    [Test]
    public void CheckJob_NamesNoReferenceFolderOfItsOwn()
    {
        var pointedElsewhere = ComparisonSteps()
            .Where(step => step.Contains("-References", StringComparison.Ordinal))
            .ToArray();

        Assert.That(pointedElsewhere, Is.Empty);
    }

    // Each comparison reads the capture its own job just took, from the folder the capture steps wrote it to.
    [Test]
    public void CheckJob_ComparesTheCapturesThisRunTook()
    {
        var capturedInto = Folders(CaptureSteps(), "-Into");
        var comparedFrom = Folders(ComparisonSteps(), "-Captures");

        Assert.Multiple(() =>
        {
            Assert.That(capturedInto.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(1), "one capture folder");
            Assert.That(comparedFrom, Is.All.EqualTo(capturedInto[0]));
        });
    }

    // The report, and the difference picture a failure leaves, are written beside the capture, so the upload
    // of that variant carries them: a comparison whose evidence never left the runner explains nothing.
    [Test]
    public void CheckJob_ComparesBeforeItUploads_SoTheReportsLeaveWithTheCaptures()
    {
        var steps = CiWorkflow.StepsOfTheJob("check");
        var lastComparison = LastIndexOf(steps, ComparisonScript);
        Assert.That(lastComparison, Is.GreaterThan(-1), "a step comparing a capture with its reference");

        var firstUpload = Array.FindIndex(
            steps,
            step => step.Contains("upload-artifact", StringComparison.Ordinal)
                && step.Contains("name: sample-", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(firstUpload, Is.GreaterThan(-1), "a step uploading a capture");
            Assert.That(lastComparison, Is.LessThan(firstUpload));
        });
    }

    /// <summary>The steps of the check job that compare a capture with its reference.</summary>
    /// <remarks>
    /// Asserted here rather than left to the test that counts them: every test below reads these steps, and
    /// a job with none of them would pass most of them having compared nothing.
    /// </remarks>
    private static string[] ComparisonSteps()
    {
        // The comparisons of the captures and no others: a named build is a picture taken another way - the
        // controlled run's two, held to the same references in SampleControlStepsTests.
        string[] comparing =
        [
            .. CiWorkflow.StepsOfTheJob("check")
                .Where(step => step.Contains(ComparisonScript, StringComparison.Ordinal))
                .Where(step => !step.Contains("-Build", StringComparison.Ordinal)),
        ];

        Assert.That(comparing, Is.Not.Empty, "steps comparing a capture with its reference");
        return comparing;
    }

    private static string[] CaptureSteps() =>
    [
        .. CiWorkflow.StepsOfTheJob("check")
            .Where(step => step.Contains(CaptureScript, StringComparison.Ordinal)),
    ];

    private static int LastIndexOf(string[] steps, string script) =>
        Array.FindLastIndex(steps, step => step.Contains(script, StringComparison.Ordinal));

    /// <summary>The folder one step names after the given argument.</summary>
    private static string[] Folders(string[] steps, string argument) =>
        [.. steps.Select(step => WordAfter(step, argument))];

    private static string VariantOf(string step) => WordAfter(step, "-Variant");

    private static string WordAfter(string step, string argument)
    {
        var words = step.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var named = Array.IndexOf(words, argument);
        Assert.That(named, Is.InRange(0, words.Length - 2), $"{argument} in '{step}'");
        return words[named + 1];
    }
}
