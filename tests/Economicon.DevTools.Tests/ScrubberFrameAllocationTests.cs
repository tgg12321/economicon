// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What the scrubber panel costs the frame, in bytes, over a program that is scrubbing: a developer watches
/// a jump of thousands of ticks and the frame that draws its progress must touch the heap not at all, because
/// a garbage collection is a hitch however small the garbage was (work/m5-replay-scrubber/goal.md,
/// <i>Done when</i>: 0 bytes per warmed frame while idle on a tick).
/// </summary>
/// <remarks>
/// The playback here is the stand-in a test moves itself, so the frames measured are the panel's own and the
/// measurement needs no recording to play: what the engine's real playback publishes to it is read off a real
/// recording in <c>Economicon.Persistence.Tests.ScrubbedRecordingInTheToolsTests</c>.
/// <see cref="Allocation.Measure"/> counts one thread, which here is the frame's, so nothing may run beside
/// this fixture.
/// </remarks>
[NonParallelizable]
public class ScrubberFrameAllocationTests
{
    private const int WarmUpFrames = 40;
    private const int MeasuredFrames = 200;

    private const string TheRecording = "core-load";

    /// <summary>A tick of the stand-in's recording the playback is held on.</summary>
    private const long TheTickItStandsAt = 5_000;

    /// <summary>The tick the jump these frames watch is heading for.</summary>
    private const long TheTickTheJumpIsHeadingFor = ScrubbingStandIn.TheRecordingsLastTick;

    [Test]
    public void AFrameOfTheTools_WithThePlaybackHeldOnATick_AllocatesNothing()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.Where = scrubbing.Where with { Tick = TheTickItStandsAt, GoingTo = TheTickItStandsAt };

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => tools.Frame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                tools.Shown(ScrubberDriven.State),
                Is.EqualTo($"Recording {TheRecording}: tick {TheTickItStandsAt} of "
                    + $"{ScrubbingStandIn.TheRecordingsLastTick}"),
                "the panel stood on that tick over every one of those frames");
        });
    }

    /// <summary>
    /// And a frame while a jump runs, which is the costlier one: the tick moves on every frame of it, so the
    /// panel writes its line again on each, and a panel building a string for that line would allocate on
    /// every frame of every jump.
    /// </summary>
    [Test]
    public void AFrameOfTheTools_WhileAJumpIsRunning_AllocatesNothing()
    {
        var scrubbing = new ScrubbingStandIn();
        using var tools = OpenedOn(scrubbing);
        scrubbing.Where = scrubbing.Where with { Jumping = true, GoingTo = TheTickTheJumpIsHeadingFor };

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            frame =>
            {
                // The jump's own progress, one tick of it a frame, as the playback's thread publishes it.
                scrubbing.Where = scrubbing.Where with { Tick = frame };
                tools.Frame();
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                tools.Shown(ScrubberDriven.State),
                Is.EqualTo($"Recording {TheRecording}: jumping to {TheTickTheJumpIsHeadingFor}, at tick "
                    + $"{WarmUpFrames + MeasuredFrames - 1} of {ScrubbingStandIn.TheRecordingsLastTick}"),
                "the panel followed the jump over every one of those frames");
        });
    }

    // The tools with the stand-in's recording open, which is where a jump of these frames starts.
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
