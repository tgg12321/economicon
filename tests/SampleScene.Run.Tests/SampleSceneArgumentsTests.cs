// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using NUnit.Framework;

namespace SampleScene.Run.Tests;

/// <summary>
/// The sample program's command line, read without a GPU: what a run is asked for, and what it says when the
/// line does not say it. Every refusal has to name the part that was wrong, because the owner reads only the
/// message the program printed.
/// </summary>
[TestFixture]
public sealed class SampleSceneArgumentsTests
{
    [Test]
    public void Parse_WithACaptureFile_TakesTheDefaultsAroundIt()
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments, Is.EqualTo(new SampleSceneArguments(
            "scene.png",
            SampleSceneArguments.DefaultSeed,
            Tick: 0,
            SampleSceneArguments.DefaultWidth,
            SampleSceneArguments.DefaultHeight,
            Modded: false,
            Press: false,
            Sound: false)));
    }

    [Test]
    public void Parse_WithAWindow_AsksForNoPicture()
    {
        var arguments = SampleSceneArguments.Parse(["--window"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Capture, Is.Null, "a windowed run writes no picture");
    }

    [Test]
    public void Parse_WithAPress_AsksForTheBoundKeyToBePressed()
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--press"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Press, Is.True);
    }

    [Test]
    public void Parse_AskingForTheTools_OpensThemOverTheScene()
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--open-the-tools"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.OpenTheTools, Is.True);
    }

    [Test]
    public void Parse_WithTheModDevelopmentOption_AsksForModDevelopmentMode()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "scene.png", ModDevelopmentMode.LaunchOption], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.ModDevelopment, Is.True);
    }

    [Test]
    public void Parse_WithoutTheModDevelopmentOption_AsksForTheGameAsItShips()
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.ModDevelopment, Is.False, "a run gets the mode only where it was asked for");
    }

    [Test]
    public void Parse_AskingForTheToolsAndAPress_IsRefusedBecauseTheToolsHoldTheKeyboard()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "scene.png", "--press", "--open-the-tools"], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--press").And.Contains("--open-the-tools"));
    }

    [Test]
    public void Parse_WithTheSoundSwitch_AsksForADevice()
    {
        var arguments = SampleSceneArguments.Parse(["--window", "--sound"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Sound, Is.True);
    }

    [Test]
    public void Parse_WithNoSoundSwitch_AsksForNoDevice()
    {
        var arguments = SampleSceneArguments.Parse(["--window"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Sound, Is.False, "a run opens a device only when its line asks for one");
    }

    [Test]
    public void Parse_WithEverySetting_ReadsThemAll()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "out/scene.png", "--seed", "7", "--tick", "12", "--size", "2560x1440", "--variant", "modded"],
            out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments, Is.EqualTo(new SampleSceneArguments(
            "out/scene.png",
            Seed: 7,
            Tick: 12,
            Width: 2560,
            Height: 1440,
            Modded: true,
            Press: false,
            Sound: false)));
    }

    [Test]
    public void Parse_AskingForAVideo_ReadsItsFileAndLength()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--record", "scene.mp4", "--seconds", "3", "--size", "1280x720"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That((arguments?.Record, arguments?.Seconds, arguments?.Width), Is.EqualTo(("scene.mp4", 3, 1280)));
    }

    [TestCase("--window")]
    [TestCase("--press")]
    [TestCase("--sound")]
    public void Parse_AskingForAVideoAndSomethingItCannotHave_IsRefused(string other)
    {
        var arguments = SampleSceneArguments.Parse(["--record", "scene.mp4", other], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--record"));
    }

    [Test]
    public void Parse_WithTheBaseVariant_LoadsNoMod()
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--variant", "base"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Modded, Is.False);
    }

    [Test]
    public void Parse_WithNothingAskingForIt_LeavesControlOff()
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Control, Is.Null, "a run serves no control unless the line asks for one");
    }

    [Test]
    public void Parse_WithAControlFolder_ServesFromItBehindAHiddenWindow()
    {
        var arguments = SampleSceneArguments.Parse(["--control", "runs/sample"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Control, Is.EqualTo("runs/sample"));
        Assert.That(arguments?.Capture, Is.Null, "a controlled run writes no picture of its own");
        Assert.That(arguments?.Window, Is.False, "a controlled run is not shown unless the line asks for it");
    }

    [Test]
    public void Parse_WithAWindowAndAControlFolder_ShowsTheWindowItServes()
    {
        var arguments = SampleSceneArguments.Parse(["--window", "--control", "runs/sample"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Window, Is.True);
        Assert.That(arguments?.Control, Is.EqualTo("runs/sample"));
    }

    [Test]
    public void Parse_WithBothACaptureAndAControlFolder_SaysOnlyOne()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "scene.png", "--control", "runs/sample"], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--capture").And.Contain("--control"));
    }

    [Test]
    public void Parse_WithNeitherAWindowNorACapture_SaysOneIsNeeded()
    {
        var arguments = SampleSceneArguments.Parse([], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--window").And.Contain("--capture"));
    }

    [Test]
    public void Parse_WithBothAWindowAndACapture_SaysOnlyOne()
    {
        var arguments = SampleSceneArguments.Parse(["--window", "--capture", "scene.png"], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--window").And.Contain("--capture"));
    }

    [TestCase("")]
    [TestCase("-")]
    [TestCase("--seed")]
    public void Parse_WithACaptureThatIsNoFile_NamesTheCapture(string file)
    {
        var arguments = SampleSceneArguments.Parse(["--capture", file], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--capture"));
    }

    [TestCase("x")]
    [TestCase("-1")]
    [TestCase("1.5")]
    [TestCase("")]
    public void Parse_WithASeedThatIsNoWholeNumber_NamesTheSeed(string seed)
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--seed", seed], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--seed").And.Contain(seed));
    }

    [TestCase("x")]
    [TestCase("-1")]
    public void Parse_WithATickThatIsNoWholeNumber_NamesTheTick(string tick)
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--tick", tick], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--tick").And.Contain(tick));
    }

    [TestCase("256")]
    [TestCase("256x")]
    [TestCase("256x128x64")]
    [TestCase("wide")]
    public void Parse_WithASizeThatIsNoPairOfSides_NamesTheSize(string size)
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--size", size], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--size").And.Contain(size));
    }

    [TestCase("0x128")]
    [TestCase("256x0")]
    [TestCase("8192x1440")]
    [TestCase("2560x8192")]
    public void Parse_WithASideOutsideWhatTheRendererTakes_NamesTheSize(string size)
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--size", size], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--size").And.Contain(size));
    }

    [Test]
    public void Parse_WithTheSizeTheFrameBudgetIsStatedAt_ReadsIt()
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--size", "2560x1440"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That((arguments?.Width, arguments?.Height), Is.EqualTo((2560, 1440)));
    }

    [TestCase("mod")]
    [TestCase("Modded")]
    [TestCase("")]
    public void Parse_WithAVariantThatIsNeitherBaseNorModded_NamesTheVariant(string variant)
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--variant", variant], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--variant"));
    }

    [Test]
    public void Parse_WithAnOptionItDoesNotKnow_NamesTheOption()
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--frames", "4"], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--frames"));
    }

    [Test]
    public void Parse_WithAnOptionMissingItsValue_NamesTheOption()
    {
        var arguments = SampleSceneArguments.Parse(["--capture", "scene.png", "--tick"], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--tick"));
    }

    [Test]
    public void Parse_WithEveryRefusal_SaysHowTheProgramIsCalled()
    {
        _ = SampleSceneArguments.Parse(["--nonsense"], out var error);

        Assert.That(error, Does.Contain(SampleSceneArguments.Usage));
    }

    [TestCase(CrashOnPurpose.OnTheFrame)]
    [TestCase(CrashOnPurpose.InTheSimulation)]
    [TestCase(CrashOnPurpose.OnAJobWorker)]
    public void Parse_AskedToFailOnAKindOfThread_TakesThatKindAndWhereTheReportGoes(string kind)
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "scene.png", "--reports", "crashes", "--crash", kind], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Crash, Is.EqualTo(kind));
        Assert.That(arguments?.Reports, Is.EqualTo("crashes"));
    }

    [TestCase("gpu")]
    [TestCase("Frame")]
    [TestCase("")]
    public void Parse_AskedToFailOnSomethingThatIsNoKindOfThread_NamesTheKindsItTakes(string kind)
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "scene.png", "--reports", "crashes", "--crash", kind], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain(CrashOnPurpose.OnAJobWorker));
    }

    /// <summary>
    /// A run that fails on purpose and has nowhere to leave its report would end with nothing to show for it,
    /// which is the opposite of what the switch is for.
    /// </summary>
    [Test]
    public void Parse_AskedToFailWithNoReportsFolder_IsRefusedAndSaysWhatIsMissing()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "scene.png", "--crash", CrashOnPurpose.OnTheFrame], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--reports"));
    }

    // A reports folder on its own is a run that plays and would leave a report if it broke: the owner runs
    // the sample that way to see what the run before it came to.
    [Test]
    public void Parse_WithAReportsFolderAndNoCrashAsked_IsARunThatPlays()
    {
        var arguments = SampleSceneArguments.Parse(["--window", "--reports", "crashes"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Reports, Is.EqualTo("crashes"));
        Assert.That(arguments?.Crash, Is.Null);
    }

    // The whole report flow, driven from the line so a run that nobody watches leaves the same bundle a
    // player's press leaves: the key the report's pack binds, the note typed into the box, the submit
    // control clicked.
    [Test]
    public void Parse_AskedToReportAMoment_CarriesTheNoteItWillType()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "scene.png", "--reports", "reports", "--report-a-moment", "the figures went red"],
            out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.ReportAMoment, Is.EqualTo("the figures went red"));
    }

    [Test]
    public void Parse_AskedToReportAMomentWithNoReportsFolder_IsRefusedAndSaysWhatIsMissing()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "scene.png", "--report-a-moment", "a note"], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--reports"));
    }

    // The open tools hold the whole keyboard, so the key the report's pack binds would never reach the
    // report and the run would draw out its patience waiting for a bundle nothing began.
    [Test]
    public void Parse_AskedToReportAMomentWithTheToolsOpen_IsRefusedBecauseTheToolsHoldTheKeyboard()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--capture", "scene.png", "--reports", "reports", "--report-a-moment", "a note", "--open-the-tools"],
            out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--open-the-tools"));
    }

    // A content folder of its own is how a run is pointed at a copy of the packs a modder may save over,
    // instead of the ones the build left beside the program.
    [Test]
    public void Parse_WithAContentFolder_ReadsItAsWhereThePacksAre()
    {
        var arguments = SampleSceneArguments.Parse(["--window", "--content", "packs-of-my-own"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Content, Is.EqualTo("packs-of-my-own"));
    }

    [Test]
    public void Parse_WithNoContentFolder_LeavesItToTheRun()
    {
        var arguments = SampleSceneArguments.Parse(["--window"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Content, Is.Null);
    }

    /// <summary>
    /// The option a developer scrubs with: the run records a run of its own into that folder and opens the
    /// recording it wrote, which is what the scrubber panel then drives
    /// (work/m5-replay-scrubber/plan.json, T7).
    /// </summary>
    [Test]
    public void Parse_AskedToScrubARunFolder_TakesTheFolderItRecordsIntoAndOpensFrom()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--window", ModDevelopmentMode.LaunchOption, "--scrub", "runs/the-run"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Scrub, Is.EqualTo("runs/the-run"));
    }

    [Test]
    public void Parse_WithoutTheScrubOption_PlaysAWorldOfItsOwn()
    {
        var arguments = SampleSceneArguments.Parse(["--window"], out var error);

        Assert.That(error, Is.Empty);
        Assert.That(arguments?.Scrub, Is.Null, "a run scrubs only where the line asked it to");
    }

    /// <summary>
    /// Mod-development mode is what composes the development tools, and their scrubber panel is the only
    /// thing that drives a playback: a run that scrubbed without them could never be taken anywhere.
    /// </summary>
    [Test]
    public void Parse_AskedToScrubWithoutModDevelopmentMode_IsRefusedBecauseNothingWouldDriveThePlayback()
    {
        var arguments = SampleSceneArguments.Parse(["--window", "--scrub", "runs/the-run"], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--scrub").And.Contains(ModDevelopmentMode.LaunchOption));
    }

    /// <summary>
    /// A moment report and a run that fails on purpose are both of a world the run plays itself: a playback
    /// has no session of its own for either to reach, so the line is refused rather than the run failing at
    /// a point the owner cannot read.
    /// </summary>
    [Test]
    public void Parse_AskedToScrubAndReportAMoment_IsRefusedBecauseAPlaybackPlaysNoWorldOfItsOwn()
    {
        var arguments = SampleSceneArguments.Parse(
            [
                "--window", ModDevelopmentMode.LaunchOption, "--scrub", "runs/the-run",
                "--reports", "reports", "--report-a-moment", "the figures went red",
            ],
            out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--scrub").And.Contains("--report-a-moment"));
    }

    [Test]
    public void Parse_AskedToScrubAndPressTheScenesKey_IsRefusedBecauseAPlaybackTakesNoCommand()
    {
        var arguments = SampleSceneArguments.Parse(
            ["--window", ModDevelopmentMode.LaunchOption, "--scrub", "runs/the-run", "--press"], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--scrub").And.Contains("--press"));
    }

    [Test]
    public void Parse_AskedToScrubAndFailOnPurpose_IsRefusedBecauseAPlaybackPlaysNoWorldOfItsOwn()
    {
        var arguments = SampleSceneArguments.Parse(
            [
                "--window", ModDevelopmentMode.LaunchOption, "--scrub", "runs/the-run",
                "--reports", "reports", "--crash", CrashOnPurpose.OnTheFrame,
            ],
            out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain("--scrub").And.Contains("--crash"));
    }
}
