// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.Core;
using Economicon.Render;
using Economicon.Reports;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// What an installed crash guard costs a frame, timed (work/crash-reports/plan.json, T10): `econ bench
/// presentation` installs none, so the same frames are drawn here with one and without one.
/// </summary>
public partial class GameHostTests
{
    // One part in a hundred of the 6.9 ms frame a game holds at 144 fps. The goal allows a guard no measurable
    // cost, and a wall clock on a shared PC cannot say zero; the allocation test beside this one is the exact half.
    private const double MostAGuardMayAddInMilliseconds = 0.069;

    // The part of the frames the guard is judged on: the time the quickest tenth of them took at most.
    private const int JudgedPercent = 10;

    // The ring a run keeps its recent lines in, the size the sample gives its own.
    private const int RingBytes = 64 * 1024;
    private const int RingLines = 512;

    /// <summary>
    /// One host draws the same frames by turns. A guarded turn has a guard installed, its marker on disk and
    /// its thread running, publishes one save, and logs a line a frame into the ring a report reads; a plain
    /// turn logs the same lines to a log without a ring, and its guard is gone. A line on every frame and a
    /// save every fifty are far more than a game makes, so this is the most a guard costs and not the usual.
    /// The quickest tenth of the frames is judged, because a guard's cost is on every frame and what other
    /// programs do is not: judged at the median, a build server whose frames came in two speeds gave the plain
    /// frames a quick round no guarded round had (run 51803935989). The median and the 99th percentile are only
    /// reported: a turn's save is one frame in fifty, so the 99th falls among the frames that published one.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void NextFrame_WithACrashGuardItsMarkerAndItsRing_CostsAFrameNothingMeasurable()
    {
        var reports = Directory.CreateTempSubdirectory("economicon-host-guard-cost-").FullName;
        try
        {
            using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
            using var host = new GameHost(
                log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 16, 8);
            GuardedAndPlainByTurns(host, reports, FramesWarmedUp);

            var (guarded, plain) = GuardedAndPlainByTurns(host, reports, FramesMeasured);
            for (var round = 1;
                round < FewestRounds
                    || (round < MostRounds && Added(guarded, plain, JudgedPercent) >= MostAGuardMayAddInMilliseconds);
                round++)
            {
                var (guardedAgain, plainAgain) = GuardedAndPlainByTurns(host, reports, FramesMeasured);
                guarded = Quieter(guarded, guardedAgain, JudgedPercent);
                plain = Quieter(plain, plainAgain, JudgedPercent);
            }

            TestContext.Out.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"""
                with a guard:    median {guarded.AtPercent(50):0.0000} ms, 99th {guarded.AtPercent(99):0.0000} ms, maximum {guarded.Maximum:0.000} ms
                without a guard: median {plain.AtPercent(50):0.0000} ms, 99th {plain.AtPercent(99):0.0000} ms, maximum {plain.Maximum:0.000} ms
                what it added:   {Added(guarded, plain, JudgedPercent):0.0000} ms at the quickest tenth, {Added(guarded, plain, 50):0.0000} ms at the median, {Added(guarded, plain, 99):0.0000} ms at the 99th, over {FramesMeasured} frames each
                """));
            Assert.That(Added(guarded, plain, JudgedPercent), Is.LessThan(MostAGuardMayAddInMilliseconds));
        }
        finally
        {
            Directory.Delete(reports, recursive: true);
        }
    }

    // As many frames of each kind, a turn of each at a time, and each kind first in every other pair, so that
    // whatever a turn leaves behind for the next falls on both.
    private static (FrameTimes Guarded, FrameTimes Plain) GuardedAndPlainByTurns(
        GameHost host, string reports, int frames)
    {
        var ring = new RecentLines(RingBytes, RingLines);
        using var ringed = new JsonLinesLog(Stream.Null, 0, LogLevel.Information, int.MaxValue, ring);
        using var ringless = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var guarded = new FrameTimes();
        var plain = new FrameTimes();
        for (var drawn = 0; drawn < frames; drawn += FramesInATurn)
        {
            var guardedFirst = drawn / FramesInATurn % 2 == 0;
            if (guardedFirst)
            {
                AGuardedTurn(host, reports, ring, ringed, guarded);
            }

            DrawAndLogFrames(host, ringless, guard: null, plain);
            if (!guardedFirst)
            {
                AGuardedTurn(host, reports, ring, ringed, guarded);
            }
        }

        return (guarded, plain);
    }

    // Installing and taking off are a start's and an exit's cost, so neither is timed.
    private static void AGuardedTurn(
        GameHost host, string reports, RecentLines ring, JsonLinesLog log, FrameTimes into)
    {
        using var guard = CrashGuard.Install(reports, TimeProvider.System, () => host.Tick, ring);
        guard.OnThread(EngineThread.Frame, () => DrawAndLogFrames(host, log, guard, into));

        // The marker's own thread replaces the file after a save, and where something else has it open there is no
        // marker for a moment (RunMarkerFile), so this waits that moment out.
        Assert.That(
            () => Directory.GetFiles(reports, "run-*.marker"),
            Is.Not.Empty.After(10).Seconds.PollEvery(1).MilliSeconds,
            "the marker was there");
    }

    private static void DrawAndLogFrames(GameHost host, JsonLinesLog log, CrashGuard? guard, FrameTimes into)
    {
        var lines = log.CreateLogger("test.frames");
        for (var frame = 0; frame < FramesInATurn; frame++)
        {
            var started = Stopwatch.GetTimestamp();
            host.NextFrame(default);
            lines.Write(LogLevel.Information, "A frame was drawn");
            if (frame == 0)
            {
                guard?.SaveWritten("saves/this-turn.esav");
            }

            into.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }
}
