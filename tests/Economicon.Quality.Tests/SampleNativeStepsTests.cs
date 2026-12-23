// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the NativeAOT job must keep saying about the sample (work/m4-sample-ci/goal.md, *Done when*, "The
/// existing NativeAOT job publishes and runs the sample"). The build games ship as is the one nobody runs
/// while developing, so a publish that quietly stopped drawing, a capture taken from the checkout rather
/// than from the published output, or a comparison that stopped running would leave the job green with the
/// shipped build unchecked.
/// </summary>
public class SampleNativeStepsTests
{
    private const string Job = "native-aot";

    private const string CaptureScript = "sample-capture.ps1";
    private const string ComparisonScript = "sample-comparison.ps1";
    private const string BuildsScript = "sample-builds.ps1";

    /// <summary>Where this job publishes the sample, as a command of the step says it.</summary>
    private const string PublishedTo = "$RUNNER_TEMP/sample-aot";

    /// <summary>
    /// The same folder as the step itself has to say it: <c>working-directory</c> is read by the workflow and
    /// not by a shell, so the runner's own variable would reach the sample unexpanded.
    /// </summary>
    private const string PublishedToAsTheStepReadsIt = "${{ runner.temp }}/sample-aot";

    /// <summary>The word the published binary's captures and their reports are marked with.</summary>
    private const string NativeBuild = "aot";

    private static readonly string[] Variants = ["base", "modded"];

    // The whole point of the job for the sample: the executable a game ships, built the way it ships, with
    // trimming and ahead-of-time warnings failing the build as every warning in this repository does.
    [Test]
    public void NativeAotJob_PublishesTheSampleItself_ForTheRunnerItRunsOn()
    {
        var publishing = StepsContaining("dotnet publish samples/SampleScene.Run")
            .Where(step => step.Contains("PublishAot=true", StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(publishing, Has.Length.EqualTo(1));
            Assert.That(publishing[0], Does.Contain("-r linux-x64"));
            Assert.That(publishing[0], Does.Contain(PublishedTo));
        });
    }

    // The publication checks the job already had: econ, the benchmark host, the font pass and the program
    // that draws. A sample added by taking one of them out would trade one proof for another.
    [TestCase("dotnet publish src/Economicon.Cli")]
    [TestCase("dotnet publish benchmarks/Economicon.Benchmarks")]
    [TestCase("dotnet publish src/Economicon.RenderSmoke")]
    [TestCase("--font-load")]
    public void NativeAotJob_KeepsThePublicationChecksItAlreadyHad(string what)
    {
        Assert.That(StepsContaining(what), Is.Not.Empty);
    }

    // Both variants, each in a step of its own, as in the check job: a modded capture that cannot draw must
    // be reported even when the base one failed first.
    [Test]
    public void NativeAotJob_CapturesBothVariantsFromThePublishedBinary_EachInAStepOfItsOwn()
    {
        var capturing = NativeCaptureSteps();

        Assert.Multiple(() =>
        {
            Assert.That(capturing, Has.Length.EqualTo(2));
            Assert.That(capturing.Select(step => WordAfter(step, "-Variant")), Is.EquivalentTo(Variants));
            Assert.That(capturing.Select(step => WordAfter(step, "-Build")), Is.All.EqualTo(NativeBuild));
        });
    }

    // Run from the published output, with the content, fonts, notices and native libraries publication
    // supplied: a capture started in the checkout could draw from files the publish never copied, and the
    // missing copy would show up in a game and not here.
    [Test]
    public void NativeAotJob_RunsThePublishedSample_FromItsOwnOutputDirectory()
    {
        var capturing = NativeCaptureSteps();

        Assert.Multiple(() =>
        {
            Assert.That(capturing, Is.All.Contains($"working-directory: {PublishedToAsTheStepReadsIt}"));
            Assert.That(capturing.Select(step => WordAfter(step, "-Sample")), Is.All.Contains(PublishedTo));
            Assert.That(capturing, Is.All.Not.Contains("-Assembly"));
        });
    }

    // The regular runtime's captures of the same run, which the two builds are compared against. Without
    // them the job could only say the published build matches a stored picture, never that the two builds of
    // this commit draw the same scene.
    [Test]
    public void NativeAotJob_CapturesBothVariantsOnTheRegularRuntime_Too()
    {
        var capturing = RegularCaptureSteps();

        Assert.Multiple(() =>
        {
            Assert.That(capturing, Has.Length.EqualTo(2));
            Assert.That(capturing.Select(step => WordAfter(step, "-Variant")), Is.EquivalentTo(Variants));
            Assert.That(capturing, Is.All.Contains("-Assembly"));
        });
    }

    // One capture specification, the helper's own defaults, which is the one every reference picture is
    // taken at: a step that asked for a size or a tick of its own would be compared with a picture of
    // another scene.
    [TestCase("-Seed")]
    [TestCase("-Tick")]
    [TestCase("-Width")]
    [TestCase("-Height")]
    public void NativeAotJob_CapturesAtTheOneRecordedSpecification(string asked)
    {
        Assert.That(CaptureSteps(), Is.All.Not.Contains(asked));
    }

    // The machine's own committed reference, for each variant, through the helper the check job uses: the
    // native pictures are held to the same stored bytes as every other build on this system.
    [Test]
    public void NativeAotJob_ComparesBothNativeCapturesWithTheCommittedReferences()
    {
        var comparing = StepsContaining(ComparisonScript);

        Assert.Multiple(() =>
        {
            Assert.That(comparing, Has.Length.EqualTo(2));
            Assert.That(comparing.Select(step => WordAfter(step, "-Variant")), Is.EquivalentTo(Variants));
            Assert.That(comparing.Select(step => WordAfter(step, "-Build")), Is.All.EqualTo(NativeBuild));

            // No references folder of its own: the helper finds this machine's own, and a step pointing it
            // elsewhere could hold the native build to a picture nobody has looked at.
            Assert.That(comparing, Is.All.Not.Contains("-References"));
        });
    }

    // The two builds of this commit, for each variant: the same pictures under the same rule, and the report
    // fields a picture cannot show - the backend, the pass order, what each pass drew.
    [Test]
    public void NativeAotJob_ComparesBothBuildsOfThisRun_PicturesAndReports()
    {
        var comparing = StepsContaining(BuildsScript);

        Assert.Multiple(() =>
        {
            Assert.That(comparing, Has.Length.EqualTo(2));
            Assert.That(comparing.Select(step => WordAfter(step, "-Variant")), Is.EquivalentTo(Variants));
            Assert.That(comparing.Select(step => WordAfter(step, "-Build")), Is.All.EqualTo(NativeBuild));
        });
    }

    // Every capture and comparison of this job reads and writes the one folder the captures went to, so both
    // builds' pictures and every report sit side by side for the uploads to take.
    [Test]
    public void NativeAotJob_ComparesTheCapturesThisRunTook()
    {
        var capturedInto = CaptureSteps().Select(step => WordAfter(step, "-Into")).ToArray();
        var comparedFrom = StepsContaining(ComparisonScript)
            .Concat(StepsContaining(BuildsScript))
            .Select(step => WordAfter(step, "-Captures"))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(capturedInto.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(1), "one capture folder");
            Assert.That(comparedFrom, Is.All.EqualTo(capturedInto[0]));
        });
    }

    // Whatever the steps before did, bounded, and with nothing after the helper to swallow its exit code:
    // the same three rules the check job's capture steps are held to, for the same reasons.
    [Test]
    public void NativeAotJob_RunsEveryCaptureAndComparison_WhateverWentBefore_Bounded_AndUnpiped()
    {
        var steps = CaptureSteps()
            .Concat(StepsContaining(ComparisonScript))
            .Concat(StepsContaining(BuildsScript))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.All.Contains("!cancelled()"));
            Assert.That(steps, Is.All.Contains("timeout-minutes:"));
            Assert.That(steps.Where(step => step.Contains('|', StringComparison.Ordinal)), Is.Empty);
        });
    }

    // The captures draw through the software driver the runner installs, as the check job's Linux captures
    // do: a capture step before that step would fail on a machine that cannot render at all.
    [Test]
    public void NativeAotJob_InstallsTheSoftwareDriver_BeforeItCaptures()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);
        var mesa = Array.FindIndex(steps, step => step.Contains("mesa-vulkan-drivers", StringComparison.Ordinal));
        var firstCapture = Array.FindIndex(steps, step => step.Contains(CaptureScript, StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(mesa, Is.GreaterThan(-1), "a step installing the software Vulkan driver");
            Assert.That(firstCapture, Is.GreaterThan(mesa));
        });
    }

    // One artifact per variant, under a name of its own: the native pictures, their reports, what the runs
    // printed and every comparison result, downloadable beside - and never over - the check job's own
    // captures of this system. They upload after a failure too, which is when they are worth having.
    [TestCase("base")]
    [TestCase("modded")]
    public void NativeAotJob_UploadsEachVariant_UnderANameOfItsOwn(string variant)
    {
        var upload = UploadStepFor(variant);

        Assert.Multiple(() =>
        {
            Assert.That(upload, Does.Contain($"name: sample-linux-x64-{NativeBuild}-{variant}"));
            Assert.That(upload, Does.Contain($"sample-linux-x64-{NativeBuild}-{variant}."));
            Assert.That(upload, Does.Contain("!cancelled()"));
            Assert.That(upload, Does.Contain("if-no-files-found: error"));
        });
    }

    // The regular runtime's capture of this run travels with it: the report of the two builds names what it
    // compared, and a disagreement is read by looking at both pictures.
    [TestCase("base")]
    [TestCase("modded")]
    public void NativeAotJob_UploadsTheRegularRuntimesCaptureOfThisRun_WithTheNativeOne(string variant)
    {
        Assert.That(UploadStepFor(variant), Does.Contain($"sample-linux-x64-{variant}."));
    }

    // Comparisons before uploads, so their reports and difference pictures leave with the pictures: a
    // comparison whose evidence never left the runner explains nothing.
    [Test]
    public void NativeAotJob_ComparesBeforeItUploads()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);
        var lastComparison = Array.FindLastIndex(
            steps,
            step => step.Contains(ComparisonScript, StringComparison.Ordinal)
                || step.Contains(BuildsScript, StringComparison.Ordinal));
        var firstUpload = Array.FindIndex(steps, NamesASampleUpload);

        Assert.Multiple(() =>
        {
            Assert.That(lastComparison, Is.GreaterThan(-1), "a step comparing the native capture");
            Assert.That(firstUpload, Is.GreaterThan(-1), "a step uploading a native capture");
            Assert.That(lastComparison, Is.LessThan(firstUpload));
        });
    }

    private static string[] StepsContaining(string what)
    {
        string[] steps =
        [
            .. CiWorkflow.StepsOfTheJob(Job).Where(step => step.Contains(what, StringComparison.Ordinal)),
        ];

        Assert.That(steps, Is.Not.Empty, $"a step of the '{Job}' job running '{what}'");
        return steps;
    }

    private static string[] CaptureSteps() => StepsContaining(CaptureScript);

    private static string[] NativeCaptureSteps() =>
        [.. CaptureSteps().Where(step => step.Contains("-Build", StringComparison.Ordinal))];

    private static string[] RegularCaptureSteps() =>
        [.. CaptureSteps().Where(step => !step.Contains("-Build", StringComparison.Ordinal))];

    private static bool NamesASampleUpload(string step) =>
        step.Contains("upload-artifact", StringComparison.Ordinal)
        && step.Contains("name: sample-", StringComparison.Ordinal);

    private static string UploadStepFor(string variant)
    {
        var uploads = CiWorkflow.StepsOfTheJob(Job)
            .Where(NamesASampleUpload)
            .Where(step => step.Contains($"name: sample-linux-x64-{NativeBuild}-{variant}", StringComparison.Ordinal))
            .ToArray();

        Assert.That(uploads, Has.Length.EqualTo(1), $"one step uploading the {variant} captures");
        return uploads[0];
    }

    /// <summary>The word one step names after the given argument.</summary>
    private static string WordAfter(string step, string argument)
    {
        var words = step.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var named = Array.IndexOf(words, argument);
        Assert.That(named, Is.InRange(0, words.Length - 2), $"{argument} in '{step}'");
        return words[named + 1];
    }
}
