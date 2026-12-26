// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the NativeAOT job must keep saying about the sample screen (work/m5-sample-screen/goal.md,
/// *Done when*, "The native build works"). The build a game ships is the one nobody runs while developing,
/// so a publish that quietly stopped drawing the screen, a capture taken from the checkout rather than from
/// the published output, or a comparison that stopped running would leave the job green with the shipped
/// build unchecked.
/// </summary>
public class SampleScreenNativeStepsTests
{
    private const string Job = "native-aot";

    private const string CaptureScript = "sample-screen-capture.ps1";
    private const string ComparisonScript = "sample-screen-comparison.ps1";
    private const string BuildsScript = "sample-screen-builds.ps1";

    /// <summary>Where this job publishes the sample screen, as a command of the step says it.</summary>
    private const string PublishedTo = "$RUNNER_TEMP/sample-screen-aot";

    /// <summary>
    /// The same folder as the step itself has to say it: <c>working-directory</c> is read by the workflow and
    /// not by a shell, so the runner's own variable would reach the sample unexpanded.
    /// </summary>
    private const string PublishedToAsTheStepReadsIt = "${{ runner.temp }}/sample-screen-aot";

    /// <summary>The word the published binary's capture and the files beside it are marked with.</summary>
    private const string NativeBuild = "aot";

    /// <summary>
    /// The case both builds draw. One of the goal's five is enough to prove the published binary draws the
    /// screen and reports what the regular runtime reports; the other four are drawn by the check job on
    /// every machine, and each costs this job another software-rendered capture.
    /// </summary>
    private const string Case = "fullhd";

    // The whole point of the job for the sample screen: the executable a game ships, built the way it ships,
    // with trimming and ahead-of-time warnings failing the build as every warning in this repository does.
    [Test]
    public void NativeAotJob_PublishesTheSampleScreenItself_ForTheRunnerItRunsOn()
    {
        var publishing = PublishSteps();

        Assert.Multiple(() =>
        {
            Assert.That(publishing, Has.Length.EqualTo(1));
            Assert.That(publishing[0], Does.Contain("-r linux-x64"));
            Assert.That(publishing[0], Does.Contain(PublishedTo));
        });
    }

    // Warnings are errors because quality/Economicon.props says so for every project, and the trim and
    // ahead-of-time analyzers run because IsAotCompatible is on there: a publish given a flag of its own, or
    // a sample that blanked either setting, would publish a build whose warnings nobody is held to.
    [Test]
    public void NativeAotJob_PublishesTheSampleScreenWithNoWarningLoweredForIt()
    {
        var project = File.ReadAllText(
            Path.Combine(Worktree.Root, "samples", "SampleScreen.Run", "SampleScreen.Run.csproj"));

        Assert.Multiple(() =>
        {
            Assert.That(PublishSteps()[0], Does.Not.Contain("TreatWarningsAsErrors"));
            Assert.That(PublishSteps()[0], Does.Not.Contain("warnaserror"));
            Assert.That(PublishSteps()[0], Does.Not.Contain("NoWarn"));
            Assert.That(project, Does.Not.Contain("TreatWarningsAsErrors"));
            Assert.That(project, Does.Not.Contain("IsAotCompatible"));
            Assert.That(project, Does.Not.Contain("NoWarn"));
        });
    }

    // Run from the published output, with the content, fonts, notices and native libraries publication
    // supplied: a capture started in the checkout could draw from files the publish never copied, and the
    // missing copy would show up in a game and not here.
    [Test]
    public void NativeAotJob_RunsThePublishedSampleScreen_FromItsOwnOutputDirectory()
    {
        var capturing = NativeCaptureSteps();

        Assert.Multiple(() =>
        {
            Assert.That(capturing, Has.Length.EqualTo(1));
            Assert.That(capturing[0], Does.Contain($"working-directory: {PublishedToAsTheStepReadsIt}"));
            Assert.That(WordAfter(capturing[0], "-Sample"), Does.Contain(PublishedTo));
            Assert.That(capturing[0], Does.Not.Contain("-Assembly"));
            Assert.That(WordAfter(capturing[0], "-Build"), Is.EqualTo(NativeBuild));
        });
    }

    // The regular runtime's capture of the same case, which the two builds are compared against. Without it
    // the job could only say the published build matches a stored picture, never that the two builds of this
    // commit draw and report the same screen.
    [Test]
    public void NativeAotJob_CapturesTheSameCaseOnTheRegularRuntime_Too()
    {
        var capturing = RegularCaptureSteps();

        Assert.Multiple(() =>
        {
            Assert.That(capturing, Has.Length.EqualTo(1));
            Assert.That(capturing[0], Does.Contain("-Assembly"));
        });
    }

    // Both builds draw the one case, and the specification is the helper's own, which is the one every
    // reference picture is taken at: a step that asked for a size or a tick of its own would be compared
    // with a picture of another screen.
    [Test]
    public void NativeAotJob_CapturesTheScreenAtTheOneRecordedSpecification()
    {
        var capturing = CaptureSteps();

        Assert.Multiple(() =>
        {
            Assert.That(capturing.Select(step => WordAfter(step, "-Case")), Is.All.EqualTo(Case));
            Assert.That(capturing, Is.All.Not.Contains("-Tick"));
            Assert.That(capturing, Is.All.Not.Contains("-Width"));
            Assert.That(capturing, Is.All.Not.Contains("-Height"));
        });
    }

    // The machine's own committed reference, through the helper the check job uses: the build games ship as
    // is held to the same stored bytes as every other build on this system.
    [Test]
    public void NativeAotJob_ComparesTheNativeScreenCaptureWithTheCommittedReference()
    {
        var comparing = StepsContaining(ComparisonScript);

        Assert.Multiple(() =>
        {
            Assert.That(comparing, Has.Length.EqualTo(1));
            Assert.That(WordAfter(comparing[0], "-Case"), Is.EqualTo(Case));
            Assert.That(WordAfter(comparing[0], "-Build"), Is.EqualTo(NativeBuild));

            // No references folder of its own: the helper finds this machine's own, and a step pointing it
            // elsewhere could hold the native build to a picture nobody has looked at.
            Assert.That(comparing[0], Does.Not.Contain("-References"));
        });
    }

    // The two builds of this commit: the same picture under the same rule, and every report field a picture
    // cannot show - the backend, the widgets laid out, the tick shown, what the text drawing did.
    [Test]
    public void NativeAotJob_ComparesBothBuildsOfThisRun_ThePictureAndTheReport()
    {
        var comparing = StepsContaining(BuildsScript);

        Assert.Multiple(() =>
        {
            Assert.That(comparing, Has.Length.EqualTo(1));
            Assert.That(WordAfter(comparing[0], "-Case"), Is.EqualTo(Case));
            Assert.That(WordAfter(comparing[0], "-Build"), Is.EqualTo(NativeBuild));
        });
    }

    // Every capture and comparison of the screen reads and writes the one folder the captures went to, so
    // both builds' pictures and both reports sit side by side for the upload to take.
    [Test]
    public void NativeAotJob_ComparesTheScreenCapturesThisRunTook()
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
    // the same three rules the check job's screen capture steps are held to, for the same reasons. This is
    // the acceptance item's "no pipe after the command".
    [Test]
    public void NativeAotJob_RunsEveryScreenStep_WhateverWentBefore_Bounded_AndUnpiped()
    {
        var steps = ScreenSteps();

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
    public void NativeAotJob_InstallsTheSoftwareDriver_BeforeItCapturesTheScreen()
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

    // One artifact holding both builds' pictures, both reports, what the runs printed and every comparison
    // result, downloadable beside - and never over - the check job's own capture of this system and case.
    // It uploads after a failure too, which is when it is worth having.
    [Test]
    public void NativeAotJob_UploadsBothBuildsScreenCaptures_UnderANameOfItsOwn()
    {
        var upload = UploadStep();

        Assert.Multiple(() =>
        {
            Assert.That(upload, Does.Contain($"name: screen-linux-x64-{NativeBuild}-{Case}"));
            Assert.That(upload, Does.Contain($"screen-linux-x64-{NativeBuild}-{Case}."));
            Assert.That(upload, Does.Contain($"screen-linux-x64-{Case}."));
            Assert.That(upload, Does.Contain("!cancelled()"));
            Assert.That(upload, Does.Contain("if-no-files-found: error"));
        });
    }

    // Comparisons before the upload, so their reports and difference pictures leave with the pictures: a
    // comparison whose evidence never left the runner explains nothing.
    [Test]
    public void NativeAotJob_ComparesTheScreenBeforeItUploads()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);
        var lastComparison = Array.FindLastIndex(
            steps,
            step => step.Contains(ComparisonScript, StringComparison.Ordinal)
                || step.Contains(BuildsScript, StringComparison.Ordinal));
        var upload = Array.FindIndex(steps, NamesTheScreenUpload);

        Assert.Multiple(() =>
        {
            Assert.That(lastComparison, Is.GreaterThan(-1), "a step comparing the native screen capture");
            Assert.That(upload, Is.GreaterThan(-1), "a step uploading the native screen capture");
            Assert.That(lastComparison, Is.LessThan(upload));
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

    private static string[] PublishSteps() =>
    [
        .. StepsContaining("dotnet publish samples/SampleScreen.Run")
            .Where(step => step.Contains("PublishAot=true", StringComparison.Ordinal)),
    ];

    private static string[] CaptureSteps() => StepsContaining(CaptureScript);

    private static string[] NativeCaptureSteps() =>
        [.. CaptureSteps().Where(step => step.Contains("-Build", StringComparison.Ordinal))];

    private static string[] RegularCaptureSteps() =>
        [.. CaptureSteps().Where(step => !step.Contains("-Build", StringComparison.Ordinal))];

    private static string[] ScreenSteps() =>
    [
        .. CaptureSteps(),
        .. StepsContaining(ComparisonScript),
        .. StepsContaining(BuildsScript),
    ];

    private static bool NamesTheScreenUpload(string step) =>
        step.Contains("upload-artifact", StringComparison.Ordinal)
        && step.Contains($"name: screen-linux-x64-{NativeBuild}-{Case}", StringComparison.Ordinal);

    private static string UploadStep()
    {
        var uploads = CiWorkflow.StepsOfTheJob(Job).Where(NamesTheScreenUpload).ToArray();

        Assert.That(uploads, Has.Length.EqualTo(1), "one step uploading the native screen captures");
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
