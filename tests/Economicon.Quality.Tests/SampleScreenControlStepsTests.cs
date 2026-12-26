// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the check job must keep saying about the driven run of the sample screen
/// (work/m5-sample-screen/goal.md, <i>Input on the next frame</i>: the five inputs driven over the control
/// API on all three systems). The run that matters is the one a run of CI drives, and a step that quietly
/// stopped running, or ran on one system, or uploaded nothing a failure could be read from, would leave every
/// job green with no input driven at all. Which machines run it is <c>ci-machines.ps1</c>'s, held in
/// CiMachinesTests; here the step is held to that flag rather than to any system named by hand.
/// </summary>
public class SampleScreenControlStepsTests
{
    private const string DrivingScript = "sample-screen-control.ps1";

    private const string ScreenProgram = "samples/SampleScreen.Run";

    // The machine's own name in the matrix: system and architecture, the two the run's file names carry.
    private const string Trail = "${{ matrix.trail }}";

    // Set on the machines whose reference pictures are committed, which are the three systems the goal names
    // and no others (ci-machines.ps1).
    private const string OnTheThreeSystems = "matrix.captures";

    // Without this the step is skipped the moment anything before it failed, and a system where injected
    // input is broken would report nothing at all rather than a red step.
    [Test]
    public void CheckJob_DrivesTheScreensInputs_WhateverTheStepsBeforeItDid()
    {
        var unconditioned = DrivingSteps()
            .Concat(BuildSteps())
            .Concat(UploadSteps())
            .Where(step => !step.Contains("!cancelled()", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unconditioned, Is.Empty);
    }

    // The three systems the goal names are the ones the matrix already flags; a step naming a system itself
    // would drift from that list.
    [Test]
    public void CheckJob_DrivesTheScreenOnTheThreeSystems_AndNamesNoSystemItself()
    {
        var steps = DrivingSteps().Concat(BuildSteps()).Concat(UploadSteps()).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.All.Contains(OnTheThreeSystems));
            Assert.That(steps, Is.All.Not.Contains("matrix.os =="));
        });
    }

    // The helper stops a stuck run itself, but only once it is serving: a step bound of its own is what ends
    // a run that never got that far, instead of holding the job to its 90-minute limit.
    [Test]
    public void CheckJob_BoundsTheStepThatDrivesTheScreen()
    {
        var unbounded = DrivingSteps()
            .Where(step => !step.Contains("timeout-minutes:", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unbounded, Is.Empty);
    }

    // The step is the script's exit code or it is nothing: a run ending in a pipe reports the last command's
    // code, so an input that never landed would leave the step green with its problems unread.
    [Test]
    public void CheckJob_PipesNothingOutOfTheDrivenScreen()
    {
        var piped = DrivingSteps().Where(step => step.Contains('|', StringComparison.Ordinal)).ToArray();

        Assert.That(piped, Is.Empty);
    }

    // The program the step drives is the one this job just built, out of the build it was built in: a step
    // naming a binary nothing here produces would drive whatever an earlier job happened to leave behind.
    [Test]
    public void CheckJob_BuildsTheScreensProgramBeforeItDrivesIt()
    {
        var steps = CiWorkflow.StepsOfTheJob("check");
        var built = Array.FindIndex(
            steps,
            step => step.Contains($"dotnet build {ScreenProgram}", StringComparison.Ordinal));
        var driven = Array.FindIndex(steps, step => step.Contains(DrivingScript, StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(built, Is.GreaterThan(-1), "a step building the sample screen's program");
            Assert.That(built, Is.LessThan(driven), "built before it is driven");
            Assert.That(
                DrivingSteps(),
                Is.All.Contains($"{ScreenProgram}/bin/Release/net10.0/SampleScreen.Run.dll"),
                "the program the build step produced");
            Assert.That(
                DrivingSteps(),
                Is.All.Contains("src/Economicon.Cli/bin/Release/net10.0/econ.dll"),
                "driven by the client that ships, not by a client of the step's own");
        });
    }

    // The run folder is the run's own, outside the folder the trees and replies are uploaded from: a served
    // run writes its connection file there, and an upload of that would say nothing about the inputs.
    [Test]
    public void CheckJob_ServesTheDrivenScreenOutOfAFolderOfItsOwn()
    {
        var droveInto = DrivingSteps().Select(step => WordAfter(step, "-Into")).ToArray();
        var folders = DrivingSteps().Select(step => WordAfter(step, "-RunFolder")).ToArray();

        Assert.That(folders, Is.All.Not.EqualTo(droveInto[0]));
    }

    // Every tree the client read, every reply, the report and both streams, under a name that says which
    // machine they came from. They upload after a failed run too, which is when they are worth having.
    [Test]
    public void CheckJob_UploadsTheDrivenScreenRun_UnderANameCarryingTheSystemAndArchitecture()
    {
        var uploads = UploadSteps();

        Assert.Multiple(() =>
        {
            Assert.That(uploads, Has.Length.EqualTo(1), "one step uploading the driven screen run");
            Assert.That(uploads[0], Does.Contain($"name: screen-{Trail}-control"));
            Assert.That(uploads[0], Does.Contain($"screen-{Trail}-control."));

            // An upload that found nothing only warns by default, and a run that drove nothing out would say
            // so in a line nobody reads while the job went green.
            Assert.That(uploads[0], Does.Contain("if-no-files-found: error"));
        });
    }

    // The upload reads the folder this job's own step drove out, so no download and no later step can stand
    // in for the run this job did.
    [Test]
    public void CheckJob_UploadsTheTreesThisRunRead()
    {
        var droveInto = DrivingSteps().Select(step => WordAfter(step, "-Into")).Single();

        Assert.That(UploadSteps()[0], Does.Contain(droveInto.Trim('"').Replace("$env:RUNNER_TEMP", "${{ runner.temp }}", StringComparison.Ordinal)));
    }

    /// <summary>The steps of the check job that drive the sample screen over the control API.</summary>
    /// <remarks>
    /// Asserted here rather than left to one test: every test above reads these steps, and a job with none
    /// of them would pass most of them having driven nothing.
    /// </remarks>
    private static string[] DrivingSteps()
    {
        string[] driving =
        [
            .. CiWorkflow.StepsOfTheJob("check")
                .Where(step => step.Contains(DrivingScript, StringComparison.Ordinal)),
        ];

        Assert.That(driving, Has.Length.EqualTo(1), "one step driving the sample screen's inputs");
        return driving;
    }

    private static string[] BuildSteps() =>
    [
        .. CiWorkflow.StepsOfTheJob("check")
            .Where(step => step.Contains($"dotnet build {ScreenProgram}", StringComparison.Ordinal)),
    ];

    private static string[] UploadSteps() =>
    [
        .. CiWorkflow.StepsOfTheJob("check")
            .Where(step => step.Contains("upload-artifact", StringComparison.Ordinal))
            .Where(step => step.Contains($"name: screen-{Trail}-control", StringComparison.Ordinal)),
    ];

    private static string WordAfter(string step, string argument)
    {
        var words = step.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var named = Array.IndexOf(words, argument);
        Assert.That(named, Is.InRange(0, words.Length - 2), $"{argument} in '{step}'");
        return words[named + 1];
    }
}
