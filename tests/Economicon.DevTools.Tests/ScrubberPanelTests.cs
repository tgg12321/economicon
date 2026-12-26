// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What the scrubber panel shows and refuses, driven by widget ID over a stand-in for the playback a game's
/// own program hands in: the recording open, where it stands, how far a jump has got, why it stopped, and
/// what a name or a tick the panel cannot use is answered with (work/m5-replay-scrubber/plan.json, T4).
/// </summary>
[NonParallelizable]
public class ScrubberPanelTests
{
    /// <summary>What the panel says where the program composing the tools scrubs no recording at all.</summary>
    private const string NothingToScrub = "This program is not scrubbing a recording.";

    private const string TheRecording = "core-load";

    /// <summary>A tick in the middle of the stand-in's recording, which it holds.</summary>
    private const long AMiddleTick = 5_000;

    private const string TunableName = "economicon.devtools:tunable-name";

    private const string TunableValue = "economicon.devtools:tunable-value";

    private const string TunableSet = "economicon.devtools:tunable-set";

    private const string TunablesAnswer = "economicon.devtools:tunables-answer";

    private const string TheHoldButton = "economicon.devtools:pause";

    private const string TheTimeStrip = "economicon.devtools:time-state";

    private const string TheConsoleEntry = "economicon.devtools:console-entry";

    private const string TheConsoleRun = "economicon.devtools:console-run";

    private const string TheTranscript = "economicon.devtools:console-transcript";

    [Test]
    public void TheScrubber_OverAProgramThatScrubsNothing_SaysSoRatherThanStandingBlank()
    {
        using var tools = ScrubberDriven.Open();

        tools.Frame();

        Assert.That(tools.Shown(ScrubberDriven.State), Is.EqualTo(NothingToScrub));
    }

    [Test]
    public void OpenTheRecording_OverAProgramThatScrubsNothing_IsRefusedWithThatReason()
    {
        using var tools = ScrubberDriven.Open();
        tools.Type(ScrubberDriven.Name, TheRecording);

        tools.Click(ScrubberDriven.OpenIt);

        Assert.That(tools.Shown(ScrubberDriven.Answer), Is.EqualTo(NothingToScrub));
    }

    [Test]
    public void TheScrubber_BeforeARecordingIsOpened_SaysThereIsNoneOpen()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = ScrubberDriven.Open(scrubbing.Scrubbing);

        tools.Frame();

        Assert.That(tools.Shown(ScrubberDriven.State), Is.EqualTo("No recording open."));
    }

    [Test]
    public void OpenTheRecording_ANameTheProgramOpens_ShowsThatRecordingAndWhereItStandsInIt()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = ScrubberDriven.Open(scrubbing.Scrubbing);
        tools.Type(ScrubberDriven.Name, TheRecording);

        tools.Click(ScrubberDriven.OpenIt);

        Assert.Multiple(() =>
        {
            Assert.That(scrubbing.Asked, Is.EqualTo(TheRecording), "the name the panel asked for");
            Assert.That(
                tools.Shown(ScrubberDriven.State),
                Is.EqualTo($"Recording {TheRecording}: before its first tick, of 10000"),
                "the recording it opened and where the playback stands in it");
            Assert.That(tools.Shown(ScrubberDriven.Answer), Is.Empty, "with nothing refused");
        });
    }

    [Test]
    public void OpenTheRecording_ANameTheProgramCannotFind_ShowsThatReasonAndOpensNothing()
    {
        var scrubbing = new ScrubbingStandIn { WhyItCannotOpen = "No recording named 'nope' was found." };
        using var tools = ScrubberDriven.Open(scrubbing.Scrubbing);
        tools.Type(ScrubberDriven.Name, "nope");

        tools.Click(ScrubberDriven.OpenIt);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Shown(ScrubberDriven.Answer), Is.EqualTo("No recording named 'nope' was found."));
            Assert.That(tools.Shown(ScrubberDriven.State), Is.EqualTo("No recording open."));
        });
    }

    [Test]
    public void OpenTheRecording_WithNothingStandingInTheField_OpensNothingAndSaysToNameOne()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = ScrubberDriven.Open(scrubbing.Scrubbing);

        tools.Click(ScrubberDriven.OpenIt);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Shown(ScrubberDriven.Answer), Is.EqualTo("Name the recording to open."));
            Assert.That(scrubbing.Asked, Is.Null, "nothing was asked of the program");
        });
    }

    [Test]
    public void JumpToTheTick_WithNoRecordingOpen_IsRefusedWithThatReasonAndAsksForNoJump()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = ScrubberDriven.Open(scrubbing.Scrubbing);
        tools.Type(ScrubberDriven.TickField, "12");

        tools.Click(ScrubberDriven.GoToTheTick);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Shown(ScrubberDriven.Answer), Is.EqualTo("No recording open."));
            Assert.That(scrubbing.Jumps, Is.Empty);
        });
    }

    [Test]
    public void JumpToTheTick_ATickPastTheRecordingsLast_IsRefusedNamingTheTicksItHolds()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        tools.Type(ScrubberDriven.TickField, "10000");

        tools.Click(ScrubberDriven.GoToTheTick);

        Assert.Multiple(() =>
        {
            Assert.That(
                tools.Shown(ScrubberDriven.Answer),
                Is.EqualTo("This recording holds ticks 0 to 9999, so it has no tick 10000."));
            Assert.That(scrubbing.Jumps, Is.Empty);
        });
    }

    [TestCase("half way", TestName = "JumpToTheTick_TextThatIsNoNumber_IsRefusedNamingWhatWasTyped")]
    [TestCase("-5", TestName = "JumpToTheTick_ATickBeforeTheFirst_IsRefusedNamingWhatWasTyped")]
    public void JumpToTheTick_TextThatIsNoTick_IsRefusedNamingWhatWasTyped(string typed)
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        tools.Type(ScrubberDriven.TickField, typed);

        tools.Click(ScrubberDriven.GoToTheTick);

        Assert.Multiple(() =>
        {
            Assert.That(
                tools.Shown(ScrubberDriven.Answer),
                Is.EqualTo($"'{typed}' is not a tick: type a whole number."));
            Assert.That(scrubbing.Jumps, Is.Empty);
        });
    }

    [Test]
    public void JumpToTheTick_WithNothingStandingInTheField_AsksForNoJumpAndSaysToTypeATick()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);

        tools.Click(ScrubberDriven.GoToTheTick);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Shown(ScrubberDriven.Answer), Is.EqualTo("Type the tick to jump to."));
            Assert.That(scrubbing.Jumps, Is.Empty);
        });
    }

    [Test]
    public void JumpToTheTick_ATickTheRecordingHolds_AsksThePlaybackForItAndRefusesNothing()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        tools.Type(ScrubberDriven.TickField, "5000");

        tools.Click(ScrubberDriven.GoToTheTick);

        Assert.Multiple(() =>
        {
            Assert.That(scrubbing.Jumps, Is.EqualTo(new[] { AMiddleTick }));
            Assert.That(tools.Shown(ScrubberDriven.Answer), Is.Empty);
            Assert.That(
                tools.Shown(ScrubberDriven.State),
                Is.EqualTo($"Recording {TheRecording}: tick {AMiddleTick} of 9999"));
        });
    }

    [Test]
    public void TheScrubber_WhileAJumpRuns_ShowsTheTickItIsGoingToAndTheOneItHasReached()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.Where = scrubbing.Where with { Tick = 1_234, GoingTo = AMiddleTick, Jumping = true };

        tools.Frame();

        Assert.That(
            tools.Shown(ScrubberDriven.State),
            Is.EqualTo($"Recording {TheRecording}: jumping to {AMiddleTick}, at tick 1234 of 9999"));
    }

    [Test]
    public void TheScrubber_WhenThePlaybackStopped_ShowsTheReasonAndTheTickItStoppedAt()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.Where = scrubbing.Where with { Stopped = "The playback reached a different state.", StoppedAt = 42 };

        tools.Frame();

        Assert.That(
            tools.Shown(ScrubberDriven.Stop),
            Is.EqualTo("Stopped at tick 42. The playback reached a different state."));
    }

    /// <summary>
    /// What the playback's own thread failed a jump with is shown as a stop is: a jump fails where it plays
    /// and not where the panel asked for it, so a playback left standing stuck would otherwise say nothing
    /// at all (work/m5-replay-scrubber/plan.json, T9; .claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void TheScrubber_WhenAJumpFailedOnThePlaybacksOwnThread_ShowsWhatItFailedWith()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.Where = scrubbing.Where with { Failure = "The recording could not be read." };

        tools.Frame();

        Assert.That(
            tools.Shown(ScrubberDriven.Failure),
            Is.EqualTo("The playback failed: The recording could not be read."));
    }

    /// <summary>
    /// And the line goes once the playback clears the failure, which it does as it carries the next order:
    /// the panel shows what stands and never a failure the playback is past.
    /// </summary>
    [Test]
    public void TheScrubber_WhenThePlaybackClearedTheFailure_SaysNothingOfItAnyMore()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.Where = scrubbing.Where with { Failure = "The recording could not be read." };
        tools.Frame();

        scrubbing.Where = scrubbing.Where with { Failure = null };
        tools.Frame();

        Assert.That(tools.Shown(ScrubberDriven.Failure), Is.Empty);
    }

    /// <summary>
    /// The playback's own thread can carry a jump and stop before the click that asked for it is done with, on
    /// a PC that puts the panel's thread aside: the reason is still one nobody has been shown.
    /// </summary>
    [Test]
    public void JumpToTheTick_WhenThePlaybackHasStoppedBeforeTheClickIsDone_StillShowsWhy()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.StopsAtOnceFor = "The playback stopped at a reload.";

        tools.Type(ScrubberDriven.TickField, "7");
        tools.Click(ScrubberDriven.GoToTheTick);
        tools.Frame();

        Assert.That(tools.Shown(ScrubberDriven.Stop), Does.EndWith("The playback stopped at a reload."));
    }

    /// <summary>And a recording refused as fast as that is shown with its reason too.</summary>
    [Test]
    public void OpenTheRecording_WhenThePlaybackHasRefusedItBeforeTheClickIsDone_StillShowsWhy()
    {
        var scrubbing = new ScrubbingStandIn { StopsAtOnceFor = "The recording is of another engine version." };

        using var tools = OpenedOn(scrubbing);
        tools.Frame();

        Assert.That(
            tools.Shown(ScrubberDriven.Stop), Does.EndWith("The recording is of another engine version."));
    }

    [Test]
    public void JumpToTheTick_WithAStopOnShow_ClearsItRatherThanLeavingItOverTheNewJump()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.Where = scrubbing.Where with { Stopped = "The playback stopped at a reload.", StoppedAt = 42 };
        tools.Frame();
        tools.Type(ScrubberDriven.TickField, "7");

        tools.Click(ScrubberDriven.GoToTheTick);

        Assert.That(tools.Shown(ScrubberDriven.Stop), Is.Empty);
    }

    [Test]
    public void JumpToTheTick_RefusedWithAStopOnShow_LeavesThatStopToBeRead()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.Where = scrubbing.Where with { Stopped = "The playback stopped at a reload.", StoppedAt = 42 };
        tools.Frame();
        tools.Type(ScrubberDriven.TickField, "10000");

        tools.Click(ScrubberDriven.GoToTheTick);

        Assert.That(
            tools.Shown(ScrubberDriven.Stop),
            Is.EqualTo("Stopped at tick 42. The playback stopped at a reload."),
            "a click the panel refused asked the playback for nothing, so its stop still stands");
    }

    [Test]
    public void OpenTheRecording_WithAStopOnShow_ClearsItRatherThanLeavingItOverTheNewRecording()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.Where = scrubbing.Where with { Stopped = "The recording was made elsewhere.", StoppedAt = -1 };
        tools.Frame();
        tools.Type(ScrubberDriven.Name, "another");

        tools.Click(ScrubberDriven.OpenIt);

        Assert.That(tools.Shown(ScrubberDriven.Stop), Is.Empty);
    }

    /// <summary>
    /// The tunables panel's own set is refused while a program is scrubbing, with the reason the playback
    /// publishes, and nothing of it reaches the run: the world a playback holds takes the commands the
    /// recording logged and nothing else (work/m5-replay-scrubber/goal.md, <i>Done when</i>).
    /// </summary>
    [Test]
    public void Set_WhileTheProgramIsScrubbing_IsRefusedWithThePlaybacksOwnReasonAndSubmitsNothing()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        tools.Type(TunableName, ListedTunables.Tunable);
        tools.Type(TunableValue, "1");

        tools.Click(TunableSet);

        Assert.Multiple(() =>
        {
            Assert.That(
                tools.Shown(TunablesAnswer),
                Is.EqualTo(ScrubbingStandIn.WhyNoCommandIsTaken),
                "the reason the playback itself gives");
            Assert.That(tools.Tunables.AChangeIsWaiting, Is.False, "and nothing was submitted to the run");
        });
    }

    /// <summary>
    /// And the controls that only hold, step and speed the playback go on working while it is scrubbed: they
    /// ask the host for its own ticks of the recording and change nothing of the world.
    /// </summary>
    [Test]
    public void Hold_WhileTheProgramIsScrubbing_HoldsTheRunAsItDoesOverARunningGame()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);

        tools.ClickAControl(TheHoldButton);

        Assert.That(tools.Shown(TheTimeStrip), Is.EqualTo("Tick 0, held at speed 3 (20 ticks a second)"));
    }

    /// <summary>
    /// A console line is handed to the game's own console while a program scrubs, exactly as it is over a
    /// running game: which lines a run takes is the registry's to say and never the panel's, so a line that
    /// only reads is answered over a replayed world too (<see cref="ConsoleEntry.ChangesTheWorld"/>).
    /// </summary>
    [Test]
    public void Run_ALineWhileTheProgramIsScrubbing_IsStillHandedToTheGamesOwnConsole()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        tools.Type(TheConsoleEntry, ConsoleOfKnownLines.TheLineItRuns);

        tools.Click(TheConsoleRun);

        Assert.That(
            tools.Shown(TheTranscript),
            Is.EqualTo("> " + ConsoleOfKnownLines.TheLineItRuns + "\n" + ConsoleOfKnownLines.TheAnswerItGives));
    }

    // The tools with that stand-in's own recording already open, which is where every jump below starts.
    private static ScrubberDriven OpenedOn(ScrubbingStandIn scrubbing)
    {
        var tools = ScrubberDriven.Open(scrubbing.Scrubbing);
        try
        {
            tools.Type(ScrubberDriven.Name, TheRecording);
            tools.Click(ScrubberDriven.OpenIt);
            return tools;
        }
        catch
        {
            tools.Dispose();
            throw;
        }
    }
}
