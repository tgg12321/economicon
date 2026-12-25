// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the check job must keep saying about the driven game of the idle sample
/// (work/m7-idle-game/goal.md, <i>Agents can play it</i>: a CI test on all three systems starts it hidden
/// with <c>--control</c>, buys, upgrades, saves, restarts the program, loads and continues, all by widget
/// ID). The run that matters is the one a run of CI drives, and a step that quietly stopped running, or ran
/// on one system only, or uploaded nothing a failure could be read from, would leave every job green with
/// nothing played. Which machines have a GPU in this workflow's sense is <c>ci-machines.ps1</c>'s, held in
/// CiMachinesTests; here the steps are held to that flag rather than to any machine named by hand.
/// </summary>
public class IdleControlStepsTests
{
    private const string ControlScript = "idle-control.ps1";

    // The machine's own name in the matrix: system and architecture, the two every file of a run is named by.
    private const string Trail = "${{ matrix.trail }}";

    // Set on the machines that draw, and on no other (ci-machines.ps1): Windows x64, Linux x64 and the Mac.
    private const string OnlyWhereAMachineDraws = "matrix.captures";

    // The game is played on whatever the gate built, but the program it starts is a Release build of its own:
    // a step naming a Debug binary would drive a game nothing else in this job ran.
    private const string TheGameItDrives = "samples/IdleGame.Run/bin/Release/net10.0/IdleGame.Run.dll";

    /// <summary>
    /// The three systems the goal names are the three the check job draws on, so a step held to that flag
    /// runs on all of them and on nothing else.
    /// </summary>
    [Test]
    public void CheckJob_PlaysTheGameWhereverAMachineDraws_AndNamesNoSystemItself()
    {
        var steps = IdleSteps();

        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.All.Contains(OnlyWhereAMachineDraws));
            Assert.That(steps, Is.All.Not.Contains("matrix.os =="));
        });
    }

    /// <summary>
    /// Without this every step is skipped the moment anything before it failed, and a system where the game
    /// cannot be played would report nothing at all rather than a red step.
    /// </summary>
    [Test]
    public void CheckJob_PlaysTheGame_WhateverTheStepsBeforeItDid()
    {
        var unconditioned = IdleSteps()
            .Where(step => !step.Contains("!cancelled()", StringComparison.Ordinal))
            .ToArray();

        Assert.That(unconditioned, Is.Empty);
    }

    /// <summary>
    /// The helper stops a stuck run itself, but only once it is serving: a step bound of its own is what ends
    /// a run that never got that far, instead of holding the job to its 90-minute limit.
    /// </summary>
    [Test]
    public void CheckJob_BoundsTheStepThatPlaysTheGame()
    {
        Assert.That(DrivingStep(), Does.Contain("timeout-minutes:"));
    }

    /// <summary>
    /// The step is the script's exit code or it is nothing: a run ending in a pipe reports the last command's
    /// code, so a game that was never played would leave the step green with its problems unread.
    /// </summary>
    [Test]
    public void CheckJob_PipesNothingOutOfTheDrivenGame()
    {
        Assert.That(DrivingStep(), Does.Not.Contain("|"));
    }

    /// <summary>
    /// The game it drives is the one it built, and the client is the engine's own: a step pointing at a
    /// binary no step built would drive whatever an earlier run of CI left on the machine.
    /// </summary>
    [Test]
    public void CheckJob_PlaysTheGameItBuilt_WithTheClientThatShips()
    {
        var driving = DrivingStep();

        Assert.Multiple(() =>
        {
            Assert.That(WordAfter(driving, "-Assembly"), Is.EqualTo(TheGameItDrives));
            Assert.That(WordAfter(driving, "-EconAssembly"), Does.Contain("econ.dll"));
            Assert.That(
                IdleSteps().Where(step => step.Contains("dotnet build samples/IdleGame.Run", StringComparison.Ordinal)),
                Has.Exactly(1).Items,
                "the step that builds the game it drives");
        });
    }

    /// <summary>The options that name a folder of a run's own, each of which must name a different one.</summary>
    private static readonly string[] FoldersTheRunsAreGiven = ["-Into", "-RunFolder", "-Saves", "-PlayerFolder"];

    /// <summary>
    /// The saves, the settings and the run folders are the runs' own, and none of them is the folder the
    /// artifacts are uploaded from: a run saving or keeping its settings in the machine's own player folder
    /// would read another run's game, and a run serving into the upload folder would bury the files a
    /// failure is read from.
    /// </summary>
    [Test]
    public void CheckJob_GivesTheRunsTheirOwnSavesSettingsAndRunFolders()
    {
        var driving = DrivingStep();
        var folders = FoldersTheRunsAreGiven.Select(option => WordAfter(driving, option)).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(folders, Is.All.Not.Null);
            Assert.That(folders, Is.Unique, "one folder used twice would hold two runs' files");
        });
    }

    /// <summary>
    /// Everything the three runs left is uploaded, and uploaded after a failed run too: a system the owner
    /// has no copy of is read from its artifact or it is not read at all.
    /// </summary>
    [Test]
    public void CheckJob_UploadsWhatTheRunsLeft_AfterAFailedRunToo()
    {
        var upload = UploadStep();

        Assert.Multiple(() =>
        {
            Assert.That(upload, Does.Contain($"name: idle-{Trail}"));
            Assert.That(upload, Does.Contain($"idle-{Trail}-*"), "every file the runs left");
            Assert.That(upload, Does.Contain("!cancelled()"), "a failed run is uploaded too");
            Assert.That(upload, Does.Contain("if-no-files-found: error"), "an upload that found nothing is red");
        });
    }

    /// <summary>
    /// The game is played before its files are uploaded: an upload before the run would carry whatever an
    /// earlier job left.
    /// </summary>
    [Test]
    public void CheckJob_PlaysTheGameBeforeItUploadsWhatItLeft()
    {
        var steps = CiWorkflow.StepsOfTheJob("check").ToArray();

        Assert.That(
            Array.FindIndex(steps, step => step.Contains(ControlScript, StringComparison.Ordinal)),
            Is.LessThan(Array.FindIndex(steps, step => step.Contains($"name: idle-{Trail}", StringComparison.Ordinal))));
    }

    /// <summary>The steps of the check job that build, play or upload the driven game.</summary>
    /// <remarks>
    /// Asserted here rather than left to the test that counts them: every test above reads these steps, and a
    /// job with none of them would pass most of them having played nothing.
    /// </remarks>
    private static string[] IdleSteps()
    {
        string[] playing =
        [
            .. CiWorkflow.StepsOfTheJob("check")
                .Where(step => step.Contains("IdleGame.Run", StringComparison.Ordinal)
                    || step.Contains(ControlScript, StringComparison.Ordinal)
                    || step.Contains($"name: idle-{Trail}", StringComparison.Ordinal)),
        ];

        Assert.That(playing, Has.Length.EqualTo(3), "the steps that build, play and upload the driven game");
        return playing;
    }

    private static string DrivingStep()
    {
        var driving = IdleSteps()
            .Where(step => step.Contains(ControlScript, StringComparison.Ordinal))
            .ToArray();

        Assert.That(driving, Has.Length.EqualTo(1), "one step playing the game");
        return driving[0];
    }

    private static string UploadStep()
    {
        var uploads = IdleSteps()
            .Where(step => step.Contains("upload-artifact", StringComparison.Ordinal))
            .ToArray();

        Assert.That(uploads, Has.Length.EqualTo(1), "one step uploading what the runs left");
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
