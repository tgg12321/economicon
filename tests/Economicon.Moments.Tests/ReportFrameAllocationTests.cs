// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Reports;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Moments.Tests;

/// <summary>
/// What waiting for the report key costs the frame, in bytes. A game holds 144 frames a second while the
/// simulation works and a garbage collection is a hitch however small the garbage was, so a game nobody is
/// reporting a moment in must touch the heap not at all: neither the frame that asks whether the key was
/// pressed, nor the ring the run keeps its recent lines in for a report to copy (goal.md, "Capture stays off
/// the frame's critical path").
/// </summary>
/// <remarks>
/// <see cref="Allocation.Measure"/> counts one thread, which here is the frame's, so nothing may run beside
/// this fixture.
/// </remarks>
[NonParallelizable]
public class ReportFrameAllocationTests
{
    private const int WarmUpFrames = 40;
    private const int MeasuredFrames = 200;

    // A box closes once, so each of these runs needs a box of its own: enough warm-up runs that the closing
    // path has been walked, and enough measured ones that a byte allocated per close cannot read as noise.
    private const int WarmUpCloses = 8;
    private const int MeasuredCloses = 32;

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-frames-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// The frame of a game nobody is reporting a moment in: the two answers a request would have left are
    /// read without waiting, and nothing else happens at all. It is the frame that runs 144 times a second
    /// for the whole run, so it has to cost nothing.
    /// </summary>
    [Test]
    public void WhatTheReportTook_WithNoKeyPressedAndNoReportBeingCollected_AllocatesNothing()
    {
        using var game = new GameThatReportsAMoment(_reports);

        var allocated = Allocation.Measure(
            WarmUpFrames, MeasuredFrames, _ => game.WhatTheReportTookThisFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(game.Reporting.Collecting, Is.Null, "no report was being collected over any of them");
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
        });
    }

    /// <summary>
    /// The frame of a game being played: a key the game's own pack bound is pressed in it, so the report's
    /// walk of the frame's keys runs in full - every event read, every binding asked what its key means and
    /// every answer compared against the action the report is on - and still touches the heap not at all.
    /// </summary>
    [Test]
    public void WhatTheReportTook_WithAKeyTheGameBoundPressedEveryFrame_AllocatesNothing()
    {
        using var game = new GameThatReportsAMoment(_reports);

        var allocated = Allocation.Measure(
            WarmUpFrames, MeasuredFrames, _ => game.AFrameWithTheGamesOwnKeyPressed());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                game.WasPressed(GameThatReportsAMoment.Walking),
                Is.True,
                "the game's own action was pressed on those frames, so the walk had a key to read");
            Assert.That(Directory.GetDirectories(_reports), Is.Empty, "and none of them started a report");
        });
    }

    /// <summary>
    /// The frame the box closes itself on, once its last word has stood its time. It is an ordinary frame of
    /// a game whose player has finished reporting, and the box is taken off view in it, so it may touch the
    /// heap no more than the frames either side of it (work/moment-report-frame/goal.md, "Done when").
    /// </summary>
    /// <remarks>
    /// Each run closes a box of its own, because a box closes once: they are all built and given their last
    /// word before the measurement, and the clock is moved past the standing time once, so what the measured
    /// runs do is the closing and nothing else.
    /// </remarks>
    [Test]
    public void CloseWhenItsLastWordHasStood_OnTheFrameTheBoxGoesOffView_AllocatesNothing()
    {
        var pack = LoadedReportPack.Read();
        Assert.That(pack.Load.Errors, Is.Empty, pack.Faults());
        var clock = new MovingClock();
        var boxes = new NoteBox[WarmUpCloses + MeasuredCloses];
        for (var box = 0; box < boxes.Length; box++)
        {
            boxes[box] = pack.Box(clock);
            boxes[box].ItsLastWord("Your report is in moments/moment-1.");
        }

        clock.Move(NoteBox.HowLongItsLastWordStands);

        var allocated = Allocation.Measure(
            WarmUpCloses, MeasuredCloses, at => boxes[at].CloseWhenItsLastWordHasStood());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(boxes[^1].IsOpen, Is.False, "the measured runs closed the boxes they were given");
        });
    }

    /// <summary>
    /// The bounded retention a report needs is the ring the run's own log appends to, so installing it must
    /// leave the logging path as free of the heap as it was: a run keeping its recent lines for a report it
    /// may never be asked for cannot pay for them on every line it writes.
    /// </summary>
    [Test]
    public void Log_ToALogKeepingTheRecentLinesAReportWouldCopy_AllocatesNothingPerLine()
    {
        var kept = new MomentReportLimits().NewRecentLog();
        using var output = new MemoryStream(new byte[4 * 1024 * 1024]);
        using var log = new JsonLinesLog(output, world: 7, LogLevel.Information, linesPerTick: 4096, kept)
        {
            Tick = 42,
            System = "market",
        };
        var logger = log.CreateLogger("the.game");

        var allocated = Allocation.Measure(
            warmUpRuns: 1_000,
            measuredRuns: 10_000,
            at => logger.Write(LogLevel.Information, "the market cleared {Lots} lots", at));

        // After the measurement, so the wait costs it nothing: the stream is written by a thread of the
        // log's own, and on a PC with little left to give that thread may not have run yet when the lines
        // stop coming. Flush is what the log promises returns with every line of them in the stream.
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(output.Position, Is.GreaterThan(0), "the lines were written as well as kept");
        });
    }
}
