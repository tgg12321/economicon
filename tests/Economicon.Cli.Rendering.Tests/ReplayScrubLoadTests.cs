// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The <c>replay-scrub</c> scene at a size the fast tier can run: the same <c>core-load</c> world recorded by
/// the same run, opened on the same playback under the same host with the same scrubber panel over it, and the
/// same jump ordered at the first measured frame, through the same code the measured row runs - over a shorter
/// recording, an earlier tick and a smaller world.
/// </summary>
/// <remarks>
/// One pass for the whole fixture: a pass owns SDL's process-wide state for its life and only one <c>App</c>
/// may exist in a process at a time (<c>PresentationSuite.ReleaseTheLatestPass</c>). The window is the size the
/// budget names, because the tools lay themselves out over a game's window and a narrower one would lay the
/// panel out differently from the measured row; what keeps the fixture in the fast tier is the world and the
/// frames, not the pixels.
/// </remarks>
// Slow: the pass the whole fixture shares records 3,000 ticks of a 4,000-entity world and draws its frames
// through a GPU, which NUnit charges to whichever test it runs first. That one reads 2.6 s on an idle PC and
// 3.1 s while the check tests the rest of the checkout beside it, over the 3 s the fast tier allows
// (.claude/rules/tests.md). Every assertion stands and the whole fixture still runs in the full check and on
// CI (work/moment-report-frame/progress.md, T5).
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class ReplayScrubLoadTests
{
    // A shorter recording and an earlier tick than the row's 10,000 and 9,000: long enough that the jump
    // outlasts every frame of the window by a wide margin even where the machine draws in software, short
    // enough that recording it and replaying it are a second each.
    private const int RecordingTicks = 3_000;
    private const long TickJumpedTo = 2_900;

    // A smaller core-load world than the row's 100,000 entities: the same module at the same ID and version,
    // so the recording's module list is the playback's, over a world whose tick is a fraction of a
    // millisecond (CoreLoadModule).
    private const int Entities = 4_000;
    private const int ChurnPerTick = 200;
    private const int FieldRows = 1_024;

    // Few frames, because the owner games on this PC while agents work and every frame here waits for the
    // GPU; the thousands of the measured row are the benchmark's.
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 6;

    private ReplayScrubLoad _load = null!;

    [OneTimeSetUp]
    public void RunThePass()
    {
        _load = ReplayScrubLoad.AtShape(new ReplayScrubShape
        {
            Width = ReplayScrubLoad.SceneWidth,
            Height = ReplayScrubLoad.SceneHeight,
            RecordingTicks = RecordingTicks,
            TickJumpedTo = TickJumpedTo,
            Threads = ReplayScrubLoad.Threads,
            Entities = Entities,
            ChurnPerTick = ChurnPerTick,
            FieldRows = FieldRows,
            WarmUpFrames = WarmUpFrames,
            MeasuredFrames = MeasuredFrames,
        });

        for (var frame = 0; frame < WarmUpFrames + MeasuredFrames; frame++)
        {
            _load.BeforeTick(frame);
            _load.RunFrame();
        }
    }

    [OneTimeTearDown]
    public void ReleaseThePass() => _load?.Dispose();

    /// <summary>
    /// The counts hold what makes this scene the one the goal asks for: the ticks the recording holds, the
    /// tick the jump was for and the threads the playback's chunks ran on. Without them a row over a shorter
    /// recording, another tick or one thread would report the same times under the same name.
    /// </summary>
    [Test]
    public void Counts_OfThePass_HoldTheRecordingTheTickJumpedToAndTheThreads()
    {
        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(counts["recordingTicks"], Is.EqualTo(RecordingTicks), "the ticks the recording holds");
            Assert.That(counts["tickJumpedTo"], Is.EqualTo(TickJumpedTo), "the tick the jump was for");
            Assert.That(counts["threads"], Is.EqualTo(ReplayScrubLoad.Threads), "the threads the playback ran on");
        });
    }

    /// <summary>
    /// The jump reaches the tick it was asked for and the world it leaves is the recording's there: a playback
    /// that walked past a difference, stopped short or never got there would leave another tick here.
    /// </summary>
    [Test]
    public void Jump_OfThePass_ReachedTheTickItWasAskedFor()
    {
        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(counts["tickTheJumpReached"], Is.EqualTo(TickJumpedTo), "the tick the jump reached");
            Assert.That(counts["ordersCarried"], Is.GreaterThan(0), "the orders the playback carried");
        });
    }

    /// <summary>
    /// Every measured frame was drawn while the jump was still running, which is the promise the row's frame
    /// times are about: a window that began or ended outside the jump would measure frames beside an idle
    /// playback and report them as a jump's.
    /// </summary>
    [Test]
    public void Pass_WhileTheJumpRan_DrewAndTimedEveryMeasuredFrame()
    {
        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(
                counts["framesDrawnWhileJumping"],
                Is.EqualTo(MeasuredFrames),
                "the measured frames drawn while the jump ran");
            Assert.That(counts["jumpTicksTimed"], Is.GreaterThan(0), "the playback's ticks timed");
            Assert.That(
                _load.PlaybackIsHeld,
                Is.True,
                "the tools hold the playback, so the only ticks of the pass are the jump's");
        });
    }

    /// <summary>
    /// Both medians are reported, so the tenth the playback's tick may be over the run that recorded it can be
    /// read straight off the row (work/m5-replay-scrubber/goal.md, <c>Performance</c>). A median of 0 ns is a
    /// number nothing can be read against.
    /// </summary>
    [Test]
    public void Pass_OfTheJump_ReportsThePlaybacksTickMedianBesideTheRecordedRuns()
    {
        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(counts["playbackTickMedianNanoseconds"], Is.GreaterThan(0), "the playback's tick median");
            Assert.That(counts["recordedTickMedianNanoseconds"], Is.GreaterThan(0), "the recorded run's tick median");
            Assert.That(
                counts["playbackTickMedianPercentOfTheRecordedRun"],
                Is.GreaterThan(0),
                "the playback's median as a percentage of the recorded run's");
        });
    }

    /// <summary>
    /// No thread of the pass allocated a byte while the jump ran: not the frame thread, not the pool the
    /// playback's chunks go to, not the host's loading threads, not the thread the panel's glyphs are
    /// rasterized on and not the watch that times the playback's ticks
    /// (.claude/rules/performance.md). The panel writes the tick it stands at, so a digit the setup never
    /// drew would be rasterized inside the window and show here.
    /// </summary>
    [Test]
    public void Pass_WhileTheJumpRan_AllocatedNoByteOnAnyThreadOfTheScene()
    {
        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(_load.BytesTheFrameThreadAllocated, Is.Zero, "the frame thread");
            Assert.That(counts["bytesTheGlyphThreadAllocatedInTheWindow"], Is.Zero, "the glyph thread");
            Assert.That(counts["bytesTheLoadingThreadsAllocatedInTheWindow"], Is.Zero, "the loading threads");
            Assert.That(counts["bytesThePoolAllocatedInTheWindow"], Is.Zero, "the playback's pool");
            Assert.That(counts["bytesTheTickWatchAllocated"], Is.Zero, "the watch that times the ticks");
        });
    }

    /// <summary>
    /// The scene found nothing wrong with its own pass: the playback never failed or stopped, the jump
    /// reached its tick, the frames were the jump's and the glyphs reached the GPU. Not the one fault that
    /// compares the playback's tick median with the recorded run's: both are measured off a wall clock in
    /// this one process, so under the whole suite on a busy PC the playback ticks beside work the recording
    /// did not have beside it, and the comparison is as much about the machine as about the scene. The tenth
    /// the goal allows is judged by the measured row on a quiet PC and by
    /// <see cref="ReplayScrubTickMedianTests"/> here.
    /// </summary>
    [Test]
    public void Pass_OfTheScene_HadNoFaultOfItsOwnBesidesTheTickMedians()
    {
        Assert.That(
            _load.Faults().Where(
                fault => !fault.StartsWith("the playback's tick median", StringComparison.Ordinal)),
            Is.Empty);
    }

    /// <summary>
    /// The last frame says where the playback stood and what the panel drew of it, so an agent can see the
    /// scene without a window (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void TheLastFrame_OfThePass_SaysWhereThePlaybackStandsAndWhatThePanelDrew()
    {
        var json = _load.LastFrameJson;

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Contain("\"tick\":"), "the tick the playback stands at");
            Assert.That(json, Does.Contain("\"goingTo\":"), "the tick the jump is for");
            Assert.That(json, Does.Contain("\"jumping\":"), "whether a jump is still running");
            Assert.That(json, Does.Contain("\"panelGlyphs\":"), "the characters of the panel drawn");
            Assert.That(_load.PanelGlyphsDrawn, Is.GreaterThan(0), "the characters of the panel drawn");
        });
    }
}
