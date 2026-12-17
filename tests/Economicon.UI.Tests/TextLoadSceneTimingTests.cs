// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// How long the CPU part of the <c>text-load</c> scene takes on this machine. It is evidence and not a
/// budget: the goal's 2 ms median is for the whole frame once the renderer draws the glyphs, and this is the
/// part that exists before it (work/m4-text/goal.md, <c>Before the renderer arrives</c>). The numbers each
/// run prints are recorded in work/m4-text/progress.md with the machine they were taken on; nothing here
/// fails on a slow machine, because a timing that fails on a loaded PC would be measuring the PC.
/// </summary>
[Category("Slow")]
[NonParallelizable]
public class TextLoadSceneTimingTests
{
    // The run length the goal asks of a scene measured here; m4-frame-bench later runs it for 10,000.
    private const int MeasuredFrames = 1_000;
    private const int WarmUpFrames = 100;

    [Test]
    public void RunFrame_AThousandFramesOfTheScene_LaysOutEveryGlyphAndReportsWhatItCost()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var scene = new TextLoadScene(log.CreateLogger("engine:text"));
        scene.ReadTheFonts();
        scene.FillTheAtlas();
        for (var frame = 0; frame < WarmUpFrames; frame++)
        {
            scene.RunFrame(frame);
        }

        var nanoseconds = new long[MeasuredFrames];
        var framesShortOfGlyphs = 0;
        for (var frame = 0; frame < MeasuredFrames; frame++)
        {
            var started = Stopwatch.GetTimestamp();
            scene.RunFrame(WarmUpFrames + frame);
            nanoseconds[frame] = Nanoseconds(Stopwatch.GetTimestamp() - started);
            if (scene.GlyphsFound != TextLoadScene.Glyphs)
            {
                framesShortOfGlyphs++;
            }
        }

        Report(nanoseconds);
        Assert.That(framesShortOfGlyphs, Is.Zero, "every measured frame had all 20,000 glyphs cached");
        Assert.That(scene.Statistics.Pending, Is.Zero);
    }

    private static long Nanoseconds(long ticks) => ticks * 1_000_000_000 / Stopwatch.Frequency;

    private static void Report(long[] nanoseconds)
    {
        var sorted = (long[])nanoseconds.Clone();
        Array.Sort(sorted);
        TestContext.Out.WriteLine(
            string.Format(
                CultureInfo.InvariantCulture,
                "text-load CPU over {0} frames: median {1:F3} ms, 99th percentile {2:F3} ms, "
                + "maximum {3:F3} ms, minimum {4:F3} ms",
                sorted.Length,
                Milliseconds(sorted[sorted.Length / 2]),
                Milliseconds(sorted[(int)(sorted.Length * 0.99)]),
                Milliseconds(sorted[^1]),
                Milliseconds(sorted[0])));
    }

    private static double Milliseconds(long nanoseconds) => nanoseconds / 1_000_000.0;
}
