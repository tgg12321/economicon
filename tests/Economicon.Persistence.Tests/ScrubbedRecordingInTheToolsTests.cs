// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.DevTools.Tests;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A recording scrubbed from the tools' own panel, driven by widget ID with no window and no graphics card:
/// opened by name, played, held, stepped and jumped in, with the panel showing where the playback stands and
/// why it stopped (work/m5-replay-scrubber/plan.json, T4, and goal.md, <i>Done when</i>).
/// </summary>
/// <remarks>
/// The recordings are the short trade-module runs the other playback tests use, which play in milliseconds:
/// what is proved here is that the panel reaches the playback and shows it, not how long a jump takes.
/// </remarks>
[TestFixture]
[Platform(Exclude = "MacOsX", Reason = "macOS makes a GPU device only on a program's main thread, where no test runs.")]
[NonParallelizable]
internal sealed class ScrubbedRecordingInTheToolsTests
{
    private const int Ticks = 6;

    private const long TheLastTick = Ticks - 1;

    /// <summary>The name the test's own program keeps its recording under.</summary>
    private const string TheRecording = "trade";

    /// <summary>A second recording, so opening another over the first is a step a test can take.</summary>
    private const string TheOtherRecording = "trade-again";

    // The tick whose logged command was recorded with another amount than the world was played with, which is
    // a checkpoint tick: the interval is 2, so ticks 0, 2 and 4 are hashed.
    private const long TheCheckpointThatDiffers = 2;

    // A checkpoint tick of a sound recording, which a jump lands on with the recording's own hash standing.
    private const long TheCheckpointThatIsHashed = 4;

    // The tick a recorded run swapped its content at, which a playback has no candidate staged for.
    private const long TheReloadTick = 3;

    // The core-load recording the one test about cancelling a jump uses: long enough that a jump of it is
    // plainly still running when the next click arrives, and short enough for the fast tier.
    private const int CoreLoadTicks = 1_200;

    // A recording the playing test lets run: at the host's own rate it would take minutes to reach the end
    // of, so the step it takes afterwards is never one past the recording's last tick.
    private const int TicksToPlayThrough = 600;

    private const long ALongJump = CoreLoadTicks - 100;

    // The frames the allocation test draws: enough warm ones that nothing one-off is counted, as every other
    // allocation test of the tools counts them (ToolsFrameAllocationTests).
    private const int WarmedFrames = 40;

    private const int MeasuredFrames = 200;

    // Recorded once: a replay is read-only to every playback of it, and recording it is the costliest part
    // of the test that uses it.
    private Replay _coreLoad = null!;

    [OneTimeSetUp]
    public void RecordTheCoreLoadRun() => _coreLoad = CoreLoadRuns.ReplayOf(CoreLoadTicks);

    [Test]
    public void TheScrubber_DrivenByWidgetIdWithNoGraphics_OpensARecordingAndShowsWhereThePlaybackStands()
    {
        using var tools = TheToolsOver(TheRecording, RecordedRuns.ReplayOf(Ticks));

        OpenedTheRecording(tools, TheRecording);

        Assert.Multiple(() =>
        {
            Assert.That(
                tools.Shown(ScrubberInTheTools.State),
                Is.EqualTo($"Recording {TheRecording}: before its first tick, of {Ticks}"),
                "the recording it opened and the ticks it holds");
            Assert.That(tools.Shown(ScrubberInTheTools.Answer), Is.Empty, "with nothing refused");
        });
    }

    [Test]
    public void TheScrubber_PlayingHoldingAndSteppingByWidgetId_PlaysTheRecordingsOwnTicks()
    {
        // A recording long enough that letting it play cannot reach its end while the test runs: a playback
        // at its last tick plays nothing more, and what is tested here is the step that follows the hold.
        using var tools = TheToolsOver(TheRecording, RecordedRuns.ReplayOf(TicksToPlayThrough));
        OpenedTheRecording(tools, TheRecording);

        tools.GoOn();
        tools.FramesUntil(() => tools.Scrub.Tick >= 0, "the playback played a tick of the recording");
        tools.Hold();
        var held = tools.Scrub.Tick;
        tools.Click("economicon.devtools:step");
        tools.FramesUntilTheRunHasAnswered();
        tools.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.GreaterThanOrEqualTo(0), "the playback was playing the recording's ticks");
            Assert.That(tools.Scrub.Tick, Is.EqualTo(held + 1), "the step played one tick of the recording");
            Assert.That(
                tools.Shown(ScrubberInTheTools.State),
                Is.EqualTo($"Recording {TheRecording}: tick {held + 1} of {TicksToPlayThrough - 1}"),
                "and the panel shows the tick it stands at");
            Assert.That(
                tools.Shown(ScrubberInTheTools.TimeState),
                Does.Contain("held"),
                "with the run held at a tick of the recording");
        });
    }

    [Test]
    public void TheScrubber_TakenToATickByWidgetId_JumpsThereAndShowsThatTick()
    {
        using var tools = TheToolsOver(TheRecording, RecordedRuns.ReplayOf(Ticks));
        OpenedTheRecording(tools, TheRecording);

        TookTheScrubberTo(tools, TheLastTick);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Scrub.Tick, Is.EqualTo(TheLastTick), "the playback stands at the tick asked for");
            Assert.That(
                tools.Shown(ScrubberInTheTools.State),
                Is.EqualTo($"Recording {TheRecording}: tick {TheLastTick} of {TheLastTick}"));
        });
    }

    [Test]
    public void TheScrubber_TakenToATickBehindWhereItStands_PlaysTheRecordingAgainAndStandsThere()
    {
        using var tools = TheToolsOver(TheRecording, RecordedRuns.ReplayOf(Ticks));
        OpenedTheRecording(tools, TheRecording);
        TookTheScrubberTo(tools, TheLastTick);

        TookTheScrubberTo(tools, 1);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Scrub.Tick, Is.EqualTo(1), "the playback stands at the earlier tick");
            Assert.That(
                tools.Shown(ScrubberInTheTools.State),
                Is.EqualTo($"Recording {TheRecording}: tick 1 of {TheLastTick}"));
        });
    }

    [Test]
    public void TheScrubber_WhileAJumpRuns_ShowsHowFarItHasGotWithoutWaitingForIt()
    {
        using var pace = new TickPace();
        pace.SlowFrom(0);
        using var tools = TheToolsOverTheCoreLoad(pace);
        OpenedTheRecording(tools, TheRecording);

        tools.Type(ScrubberInTheTools.TickField, ALongJump.ToString(null as IFormatProvider));
        tools.Click(ScrubberInTheTools.GoToTheTick);
        tools.Frame();

        var shown = tools.Shown(ScrubberInTheTools.State);
        Assert.That(
            shown,
            Does.StartWith($"Recording {TheRecording}: jumping to {ALongJump}, at tick ")
                .And.EndWith($" of {CoreLoadTicks - 1}"),
            "the panel shows the tick the jump is heading for and the one it has reached");
    }

    [Test]
    public void TheScrubber_TakenToATickWhileAJumpRuns_AbandonsItAndGoesToTheNewerTick()
    {
        // The first jump is asked for and not waited for: the second is given while the playback is still
        // carrying it, which is a developer taking the scrubber somewhere else before it has arrived. Every
        // tick past the one the second asks for is slow, so the first is still running when it is given.
        using var pace = new TickPace();
        pace.SlowFrom(2);
        using var tools = TheToolsOverTheCoreLoad(pace);
        OpenedTheRecording(tools, TheRecording);
        tools.Type(ScrubberInTheTools.TickField, ALongJump.ToString(null as IFormatProvider));
        tools.Click(ScrubberInTheTools.GoToTheTick);
        var stillRunning = tools.Scrub.Jumping;
        TookTheScrubberTo(tools, 1);

        Assert.Multiple(() =>
        {
            Assert.That(stillRunning, Is.True, "the first jump was still running when the second was given");
            Assert.That(tools.Scrub.Tick, Is.EqualTo(1), "the playback stands at the newer tick");
            Assert.That(tools.Scrub.GoingTo, Is.EqualTo(1), "which is the one it was heading for");
            Assert.That(
                tools.Shown(ScrubberInTheTools.State),
                Is.EqualTo($"Recording {TheRecording}: tick 1 of {CoreLoadTicks - 1}"));
        });
    }

    [Test]
    public void TheScrubber_WhenACheckpointHashDiffers_ShowsThatReasonWithTheTickItStoppedAt()
    {
        using var tools = TheToolsOver(
            TheRecording, RecordedRuns.ReplayOf(Ticks, changedAt: TheCheckpointThatDiffers));
        OpenedTheRecording(tools, TheRecording);

        TookTheScrubberTo(tools, TheLastTick);

        Assert.That(
            tools.Shown(ScrubberInTheTools.Stop),
            Does.StartWith($"Stopped at tick {TheCheckpointThatDiffers}.")
                .And.Contain("a different state"),
            "the engine's own reason for the stop, with the checkpoint it stopped at");
    }

    [Test]
    public void TheScrubber_OpeningARecordingMadeByAnotherEngineVersion_ShowsThatReason()
    {
        using var tools = TheToolsOver(TheRecording, TheRecordingOfAnotherEngineVersion());

        OpenedTheRecording(tools, TheRecording);

        Assert.That(
            tools.Shown(ScrubberInTheTools.Stop),
            Does.StartWith($"Stopped at tick {ReplayScrub.BeforeTheFirstTick}.")
                .And.Contain("engine version"),
            "the recording was refused before a tick of it ran");
    }

    [Test]
    public void TheScrubber_JumpingPastARecordedContentReload_ShowsThatReasonWithTheTickItAppliedAt()
    {
        using var tools = TheToolsOver(TheRecording, TheRecordingThatReloadedItsContent());
        OpenedTheRecording(tools, TheRecording);

        TookTheScrubberTo(tools, TheLastTick);

        Assert.That(
            tools.Shown(ScrubberInTheTools.Stop),
            Does.StartWith($"Stopped at tick {TheReloadTick}.").And.Contain("reload"),
            "the engine's own reason, with the tick the swap applied at");
    }

    [Test]
    public void TheScrubber_OpeningAnotherRecordingAfterAStop_ClearsWhatItShowed()
    {
        using var tools = TheToolsOver(
            TheRecording,
            TheRecordingThatReloadedItsContent(),
            TheOtherRecording,
            RecordedRuns.ReplayOf(Ticks));
        OpenedTheRecording(tools, TheRecording);
        TookTheScrubberTo(tools, TheLastTick);
        Assert.That(tools.Shown(ScrubberInTheTools.Stop), Is.Not.Empty, "the stop was shown");

        OpenedTheRecording(tools, TheOtherRecording);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Shown(ScrubberInTheTools.Stop), Is.Empty, "and the next recording cleared it");
            Assert.That(
                tools.Shown(ScrubberInTheTools.State),
                Is.EqualTo($"Recording {TheOtherRecording}: before its first tick, of {Ticks}"));
        });
    }

    [Test]
    public void TheScrubber_TakenToATickTheRecordingDoesNotHold_IsRefusedAndLeavesThePlaybackWhereItStands()
    {
        using var tools = TheToolsOver(TheRecording, RecordedRuns.ReplayOf(Ticks));
        OpenedTheRecording(tools, TheRecording);
        TookTheScrubberTo(tools, 1);

        tools.Type(ScrubberInTheTools.TickField, Ticks.ToString(null as IFormatProvider));
        tools.Click(ScrubberInTheTools.GoToTheTick);

        Assert.Multiple(() =>
        {
            Assert.That(
                tools.Shown(ScrubberInTheTools.Answer),
                Is.EqualTo($"This recording holds ticks 0 to {TheLastTick}, so it has no tick {Ticks}."));
            Assert.That(tools.Scrub.Tick, Is.EqualTo(1), "and the playback stands where it stood");
        });
    }

    /// <summary>
    /// A tick the panel refused, corrected by widget ID alone and jumped to: the field a refused tick stands
    /// in is emptied by the editing actions the keyboard itself fires, so an agent with no keyboard is never
    /// left with a scrubber it cannot jump (work/m5-replay-scrubber/plan.json, T10). The refusal stays on
    /// show while the field is corrected, and is cleared by the jump that follows it.
    /// </summary>
    [Test]
    public void TheScrubber_TakenToAGoodTickAfterOneItRefused_IsCorrectedByWidgetIdAndLandsWithTheRecordingsHash()
    {
        var recorded = RecordedRuns.ReplayOf(Ticks);
        using var tools = TheToolsOver(TheRecording, recorded);
        OpenedTheRecording(tools, TheRecording);
        tools.Type(ScrubberInTheTools.TickField, Ticks.ToString(null as IFormatProvider));
        tools.Click(ScrubberInTheTools.GoToTheTick);
        var refused = tools.Shown(ScrubberInTheTools.Answer);

        EmptiedTheField(tools, ScrubberInTheTools.TickField);
        var stillRefused = tools.Shown(ScrubberInTheTools.Answer);
        TookTheScrubberTo(tools, TheCheckpointThatIsHashed);

        Assert.Multiple(() =>
        {
            Assert.That(
                refused,
                Is.EqualTo($"This recording holds ticks 0 to {TheLastTick}, so it has no tick {Ticks}."),
                "the panel refused the tick the recording does not hold");
            Assert.That(stillRefused, Is.EqualTo(refused), "and leaves that sentence up while it is corrected");
            Assert.That(
                tools.Scrub.Tick,
                Is.EqualTo(TheCheckpointThatIsHashed),
                "the scrubber stands at the tick typed after it");
            Assert.That(
                tools.Scrub.HashThere,
                Is.EqualTo(recorded.Checkpoints.Single(at => at.Tick == TheCheckpointThatIsHashed).Hash),
                "with the recording's own hash for that checkpoint");
            Assert.That(tools.Shown(ScrubberInTheTools.Answer), Is.Empty, "and the refusal cleared by the jump");
        });
    }

    private static Replay TheRecordingOfAnotherEngineVersion()
    {
        var bytes = RecordedRuns.BytesOf(Ticks);
        Replays.SetSimulationVersion(bytes, EngineInfo.SimulationVersion + 1);
        return Replays.ReadFrom(bytes);
    }

    private static Replay TheRecordingThatReloadedItsContent() =>
        RecordedRuns.ReloadedReplayOf(Ticks, TheReloadTick, ReplayContentTests.OfTheSamplePack());

    // The tools over the core-load recording, which the two tests about a jump in flight use: a jump of it
    // takes hundreds of milliseconds, so it is plainly still running on the frame after the click.
    private ScrubberInTheTools TheToolsOverTheCoreLoad(TickPace pace) =>
        ScrubberInTheTools.Open(
            pace.TheLoadAndTheDemo,
            new Dictionary<string, Replay>(StringComparer.Ordinal) { [TheRecording] = _coreLoad });

    // The tools over a host playing nothing yet, with those recordings for the panel to open by name.
    /// <summary>
    /// The tunables panel's own set over a recording really being scrubbed: refused with the reason the
    /// engine's playback itself gives, with nothing submitted to the run and the state of the world the
    /// playback holds exactly where the jump left it (work/m5-replay-scrubber/goal.md, <i>Done when</i>,
    /// read-only). What the panel does with that reason is proved over the stand-in
    /// (<c>Economicon.DevTools.Tests.ScrubberPanelTests</c>); what is proved here is that the reason comes
    /// off the real playback.
    /// </summary>
    [Test]
    public void Set_OverARecordingBeingScrubbed_IsRefusedWithThePlaybacksOwnReason_AndLeavesItsWorldStanding()
    {
        var recorded = RecordedRuns.ReplayOf(Ticks);
        using var tools = TheToolsOver(TheRecording, recorded);
        OpenedTheRecording(tools, TheRecording);
        TookTheScrubberTo(tools, TheCheckpointThatIsHashed);
        var hashThere = tools.Scrub.StateHashNow();

        tools.Type(ScrubberInTheTools.TunableName, ListedTunables.Tunable);
        tools.Type(ScrubberInTheTools.TunableValue, "1");
        tools.Click(ScrubberInTheTools.SetTheTunable);
        tools.Frame();
        TestContext.Out.WriteLine(tools.Shown(ScrubberInTheTools.TunablesAnswer));

        Assert.Multiple(() =>
        {
            Assert.That(
                tools.Shown(ScrubberInTheTools.TunablesAnswer),
                Is.EqualTo(ReplayScrub.TakesNoCommand),
                "the panel says why the world takes no change of its own");
            Assert.That(tools.Tunables.AChangeIsWaiting, Is.False, "and nothing was submitted to the run");
            Assert.That(
                tools.Scrub.StateHashNow(),
                Is.EqualTo(hashThere),
                "the world the playback holds is the one the jump landed on");
        });
    }

    /// <summary>
    /// What a frame costs with the tools open over a real recording held on a tick: nothing at all. The whole
    /// chain is in it - the program reading where its playback stands, the panel writing that line, the three
    /// other tools and the host's own frame - because a developer scrubbing watches the frame go on
    /// (work/m5-replay-scrubber/goal.md, <i>Done when</i>: 0 bytes per warmed frame while idle on a tick).
    /// </summary>
    /// <remarks>
    /// A frame while a jump is running is measured over the playback stand-in, whose ticks a test moves
    /// itself (<c>Economicon.DevTools.Tests.ScrubberFrameAllocationTests</c>): how far a jump of a real
    /// recording gets in 240 frames is the PC's business, and a measurement that needed the jump to outlast
    /// them would pass or fail by how busy the machine was.
    /// </remarks>
    [Test]
    public void AFrameOverARecordingHeldOnATick_AfterItIsWarm_AllocatesNothing()
    {
        using var tools = TheToolsOver(TheRecording, RecordedRuns.ReplayOf(Ticks));
        OpenedTheRecording(tools, TheRecording);
        TookTheScrubberTo(tools, TheCheckpointThatIsHashed);

        var allocated = Allocation.Measure(WarmedFrames, MeasuredFrames, _ => tools.Frame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero, "the thread that draws the frame");
            Assert.That(
                tools.Shown(ScrubberInTheTools.State),
                Is.EqualTo($"Recording {TheRecording}: tick {TheCheckpointThatIsHashed} of {TheLastTick}"),
                "the playback stood on that tick over every one of those frames");
        });
    }

    private static ScrubberInTheTools TheToolsOver(string name, Replay recording) =>
        ScrubberInTheTools.Open(
            RecordedRuns.TheTradeModule, new Dictionary<string, Replay>(StringComparer.Ordinal)
            {
                [name] = recording,
            });

    private static ScrubberInTheTools TheToolsOver(
        string name, Replay recording, string otherName, Replay other) =>
        ScrubberInTheTools.Open(
            RecordedRuns.TheTradeModule, new Dictionary<string, Replay>(StringComparer.Ordinal)
            {
                [name] = recording,
                [otherName] = other,
            });

    // Names a recording in the panel's own field and opens it, then draws frames until the playback has
    // carried that order, which is what a developer who has clicked Open waits for. The run is held first,
    // so the playback plays no tick of its own while the test reads where the panel says it stands.
    private static void OpenedTheRecording(ScrubberInTheTools tools, string name)
    {
        tools.Hold();
        tools.Type(ScrubberInTheTools.Name, name);
        tools.Click(ScrubberInTheTools.OpenIt);
        tools.FramesUntilThePlaybackStands();
        tools.Frame();
    }

    // Takes the scrubber to a tick and draws frames until the playback stands there, which is the jump
    // landing rather than the click being answered: the click never waits for it.
    private static void TookTheScrubberTo(ScrubberInTheTools tools, long tick)
    {
        tools.Type(ScrubberInTheTools.TickField, tick.ToString(null as IFormatProvider));
        tools.Click(ScrubberInTheTools.GoToTheTick);
        tools.FramesUntilThePlaybackStands();
        tools.Frame();
    }

    // Empties one of the panel's fields with no keyboard at all: the field is given the keyboard, which a
    // click on the button beside it took away, and the two editing actions a person would press then take
    // everything in it. The field must answer both, or the agent is still typing after whatever stood there.
    private static void EmptiedTheField(ScrubberInTheTools tools, string id)
    {
        tools.Focus(id);
        Assert.Multiple(() =>
        {
            Assert.That(tools.Edit("economicon.ui:select-all"), Is.EqualTo(id), "select all");
            Assert.That(tools.Edit("economicon.ui:delete-back"), Is.EqualTo(id), "delete back");
        });

        tools.Frame();
    }
}
