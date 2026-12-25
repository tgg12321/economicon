// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The per-frame update runs on the frame thread for every glyph on screen, so in steady state it must
/// allocate nothing (design section 9): a collection in the middle of a frame is a hitch. That holds whether
/// the glyphs are all there or all missing - a frame that asks for glyphs nothing has rasterized yet is the
/// first frame of every screen of text. The fixture runs on its own, because an exact byte count needs a
/// worker NUnit is not running other fixtures on.
/// </summary>
[NonParallelizable]
public class GlyphSupplyAllocationTests
{
    private const int PageSize = 512;
    private const int Padding = 1;
    private const int Size = 16;
    private const int Font = 0;
    private const int FirstGlyph = 2;
    private const int Glyphs = 90;
    private const int Budget = 64 * 1024;

    // Allocation.Measure runs the code once for each warm-up run and once for each measured run.
    private const int WarmUpRuns = 4;
    private const int MeasuredRuns = 64;

    // The frame the growing run starts from: one glyph, so every measured frame after the warm-up asks for
    // more missing glyphs than any frame before it did.
    private const int FirstFramesGlyphs = 1;

    // The run that asks for the atlas to be emptied and filled again: far enough into the measured runs that
    // the warm-up cannot have paid for the map it fills afterwards, and early enough that the glyphs are all
    // back by the last run.
    private const int RefillAtRun = WarmUpRuns + 16;

    // A dictionary made empty holds 3 glyphs, then 7, then 17, then 37: a frame that found this many had a
    // map that grew past three of those points, and every one of them would have been a frame-thread
    // allocation.
    private const int GlyphsThatProveTheMapGrew = 37;

    // How long a run draws waiting for the glyphs it asked for, so a run whose glyphs never arrive ends the
    // test on its count instead of hanging it. Time and not frames: these frames are far quicker than the
    // rasterizing thread's turn on a busy PC.
    private static readonly TimeSpan LongestAGlyphWaits = TimeSpan.FromSeconds(10);

    [Test]
    public void StartFrameAndTryGet_GlyphsTheAtlasHoldsAfterWarmUp_AllocateNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var supply = new GlyphSupply(
            new GlyphAtlas(PageSize, pageCount: 1, Padding),
            BoxFonts.Ready(log.CreateLogger("engine:text")),
            Budget,
            log.CreateLogger("engine:text"));
        AskUntilEveryGlyphIsThere(supply);

        var found = 0;
        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            supply.StartFrame();
            for (var glyph = FirstGlyph; glyph < FirstGlyph + Glyphs; glyph++)
            {
                if (supply.TryGet(Font, Size, glyph, out _))
                {
                    found++;
                }
            }
        });

        Assert.That(found, Is.EqualTo((WarmUpRuns + MeasuredRuns) * Glyphs), "every glyph was there");
        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public void StartFrameAndTryGet_GlyphsNothingHasRasterizedYetAfterWarmUp_AllocateNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var supply = new GlyphSupply(
            new GlyphAtlas(PageSize, pageCount: 1, Padding),
            BoxFonts.Ready(log.CreateLogger("engine:text")),
            Budget,
            log.CreateLogger("engine:text"));

        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            supply.StartFrame();
            for (var glyph = FirstGlyph; glyph < FirstGlyph + Glyphs; glyph++)
            {
                supply.TryGet(Font, Size, glyph, out _);
            }
        });

        Assert.That(supply.Statistics.Pending, Is.EqualTo(Glyphs), "nothing rasterized them");
        Assert.That(bytes, Is.Zero);
    }

    // The bug this catches: the set of what a frame has asked for was made empty and grew with the frame
    // that asked for the most so far, so a screen of text whose missing glyphs keep growing - the refilling
    // text scene, whose atlas is thrown out and filled again under it - resized it on the frame thread,
    // hundreds of frames in.
    [Test]
    public void StartFrameAndTryGet_AFrameAskingForMoreMissingGlyphsThanAnyBeforeIt_AllocatesNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var supply = new GlyphSupply(
            new GlyphAtlas(PageSize, pageCount: 1, Padding),
            BoxFonts.Ready(log.CreateLogger("engine:text")),
            Budget,
            log.CreateLogger("engine:text"));

        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            supply.StartFrame();
            for (var glyph = FirstGlyph; glyph < FirstGlyph + FirstFramesGlyphs + run; glyph++)
            {
                supply.TryGet(Font, Size, glyph, out _);
            }
        });

        Assert.That(
            supply.Statistics.Pending,
            Is.EqualTo(FirstFramesGlyphs + WarmUpRuns + MeasuredRuns - 1),
            "the last frame asked for the most");
        Assert.That(bytes, Is.Zero);
    }

    // The bug this catches: the frame thread's own map of where every glyph sits was made empty, so taking in
    // the glyphs the rasterizing thread had placed grew it on the frame thread - about a kilobyte every time
    // its buckets doubled. It is the frame-load scene's flake: the scene's text keeps asking for glyphs it
    // has not seen, and the map crossed another of the dictionary's growth points on some runs and not others.
    [Test]
    public void StartFrame_TakingInGlyphsWhileTheAtlasRefills_AllocatesNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var supply = new GlyphSupply(
            new GlyphAtlas(PageSize, pageCount: 1, Padding),
            BoxFonts.Ready(log.CreateLogger("engine:text")),
            Budget,
            log.CreateLogger("engine:text"));

        var foundInTheLastFrame = 0;
        var stop = 0;
        var rasterizing = new ThreadOfItsOwn(() => RasterizeUntilStopped(supply, ref stop));
        long bytes;
        try
        {
            bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
            {
                var wanted = FirstFramesGlyphs + run;
                var spinner = new SpinWait();
                var found = 0;
                var started = Stopwatch.GetTimestamp();
                while (found < wanted && Stopwatch.GetElapsedTime(started) < LongestAGlyphWaits)
                {
                    supply.StartFrame();
                    found = 0;
                    for (var glyph = FirstGlyph; glyph < FirstGlyph + wanted; glyph++)
                    {
                        if (supply.TryGet(Font, Size, glyph, out _))
                        {
                            found++;
                        }
                    }

                    // Never a millisecond: a sleeping frame thread would make this test seconds long.
                    spinner.SpinOnce(sleep1Threshold: -1);
                }

                foundInTheLastFrame = found;
                if (run == RefillAtRun)
                {
                    supply.RefillOnTheNextPass();
                }
            });
        }
        finally
        {
            Volatile.Write(ref stop, 1);
            rasterizing.Join();
        }

        Assert.That(supply.Statistics.Refills, Is.EqualTo(1), "the atlas was emptied and filled again");
        Assert.That(
            foundInTheLastFrame,
            Is.GreaterThanOrEqualTo(GlyphsThatProveTheMapGrew),
            "the map held more glyphs than it could have been made with");
        Assert.That(bytes, Is.Zero);
    }

    // Rasterizes beside the frames, as the scenes do, until the frame thread has finished measuring. The
    // spin keeps a pass that has nothing to do from pinning a core beside the thread being measured.
    private static void RasterizeUntilStopped(GlyphSupply supply, ref int stop)
    {
        var spinner = new SpinWait();
        while (Volatile.Read(ref stop) == 0)
        {
            supply.Rasterize();
            spinner.SpinOnce();
        }
    }

    private static void AskUntilEveryGlyphIsThere(GlyphSupply supply)
    {
        for (var frame = 0; frame < Glyphs + 2; frame++)
        {
            supply.StartFrame();
            var missing = 0;
            for (var glyph = FirstGlyph; glyph < FirstGlyph + Glyphs; glyph++)
            {
                if (!supply.TryGet(Font, Size, glyph, out _))
                {
                    missing++;
                }
            }

            if (missing == 0)
            {
                return;
            }

            var rasterizing = new ThreadOfItsOwn(() => supply.Rasterize());
            rasterizing.Join();
        }

        Assert.Fail("the glyphs never all arrived");
    }
}
