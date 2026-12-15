// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The CPU side of the <c>text-load</c> scene: it really does put 20,000 glyphs on screen with 2,000 of them
/// changing every frame, and once the glyphs are cached a frame of it allocates nothing. A collection in the
/// middle of a frame is a hitch (design section 9), and this is the whole frame path text has before the
/// renderer arrives: writing the counts, layout, and the atlas lookups. The fixture runs on its own, because
/// an exact byte count needs a worker NUnit is not running other fixtures on.
/// </summary>
[NonParallelizable]
public class TextLoadSceneTests
{
    // Allocation.Measure runs the frame once for each warm-up run and once for each measured run.
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 16;

    [Test]
    public void RunFrame_TheSceneOnceItsFontsAreRead_LaysOutTwentyThousandGlyphsAndFindsThemAll()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var scene = new TextLoadScene(log.CreateLogger("engine:text"));
        scene.ReadTheFonts();

        scene.FillTheAtlas();

        Assert.That(scene.GlyphsLaidOut, Is.EqualTo(TextLoadScene.Glyphs));
        Assert.That(scene.GlyphsFound, Is.EqualTo(TextLoadScene.Glyphs));
        Assert.That(scene.Statistics.Pending, Is.Zero);
        Assert.That(scene.Statistics.Refills, Is.Zero, "every glyph the scene draws fits one page");

        // 52 letters in each of the two fonts, and the ten digits in the body font: the 20,000 glyphs on
        // screen are this many distinct ones, which is what makes the frame a cache lookup and not a
        // rasterizing job.
        Assert.That(scene.Statistics.GlyphsCached, Is.EqualTo((2 * 52) + 10));
    }

    [Test]
    public void RunFrame_BeforeTheFontsAreRead_LaysOutNothingAndNeverWaitsForThem()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var scene = new TextLoadScene(log.CreateLogger("engine:text"));

        scene.RunFrame(0);

        Assert.That(scene.GlyphsLaidOut, Is.Zero);
        Assert.That(scene.GlyphsFound, Is.Zero);
    }

    [Test]
    public void CountFor_OneFrameAndTheNext_ChangesEveryDigitOfEveryRow()
    {
        var changed = 0;
        for (var row = 0; row < TextLoadScene.Rows; row++)
        {
            changed += DigitsThatDiffer(
                CountFor(frame: 7, row), CountFor(frame: 8, row));
        }

        Assert.That(changed, Is.EqualTo(TextLoadScene.ChangingGlyphs));
    }

    [Test]
    public void RunFrame_TwentyThousandCachedGlyphsAFrameAfterWarmUp_AllocatesNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var scene = new TextLoadScene(log.CreateLogger("engine:text"));
        scene.ReadTheFonts();
        scene.FillTheAtlas();

        var bytes = Allocation.Measure(WarmUpFrames, MeasuredFrames, scene.RunFrame);

        Assert.That(
            scene.GlyphsFound,
            Is.EqualTo(TextLoadScene.Glyphs),
            "the last measured frame found every glyph cached");
        Assert.That(scene.Statistics.Pending, Is.Zero, "nothing was waiting on the rasterizing");
        Assert.That(bytes, Is.Zero);
    }

    private static int CountFor(int frame, int row) => TextLoadScene.CountFor(frame, row);

    // The digits of two four-digit counts that are not the same digit in the same place.
    private static int DigitsThatDiffer(int before, int after)
    {
        var first = before.ToString(CultureInfo.InvariantCulture);
        var second = after.ToString(CultureInfo.InvariantCulture);
        Assert.That(first, Has.Length.EqualTo(TextLoadScene.DigitGlyphs));
        Assert.That(second, Has.Length.EqualTo(TextLoadScene.DigitGlyphs));
        return first.Where((digit, place) => digit != second[place]).Count();
    }
}
