// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What the atlas reports about itself, and the JSON an agent reads it as. Without these an agent cannot see
/// whether the atlas is filling up or thrashing without a window to look at.
/// </summary>
public class GlyphAtlasStatisticsTests
{
    private const int PageSize = 64;
    private const int Padding = 1;
    private const int Size = 16;
    private const int Font = 0;
    private const int A = 34;
    private const int G = 40;

    private static readonly string[] EveryField =
        ["pages", "fractionUsed", "glyphsCached", "rasterizedThisFrame", "pending", "evicted", "refills"];

    private readonly BoxFontFace _face = new();

    [Test]
    public void Statistics_AnAtlasNothingHasAskedFor_ReportsNoPagesAndNothingCached()
    {
        var statistics = new GlyphAtlas(PageSize, pageCount: 2, Padding).Statistics;

        Assert.That(statistics, Is.EqualTo(default(AtlasStatistics)));
    }

    [Test]
    public void Statistics_GlyphsOnTwoPages_CountsThePagesTheGlyphsAndTheFractionOfThemUsed()
    {
        // A 16-pixel page holds one 8 by 8 glyph with its padding, so the second glyph opens the second page.
        var atlas = new GlyphAtlas(pageSize: 16, pageCount: 4, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out _);
        atlas.TryRasterize(Font, Size, G, _face, out _);

        var statistics = atlas.Statistics;

        Assert.That(statistics.Pages, Is.EqualTo(2));
        Assert.That(statistics.GlyphsCached, Is.EqualTo(2));
        // Two glyphs of 8 by 8, each reserving 10 by 10 with its padding, over two 16 by 16 pages.
        Assert.That(statistics.FractionUsed, Is.EqualTo(2 * 10 * 10 / (2.0 * 16 * 16)));
    }

    [Test]
    public void Statistics_AfterRasterizing_CountsWhatWasRasterizedSinceTheFrameStarted()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out _);
        atlas.TryRasterize(Font, Size, G, _face, out _);

        Assert.That(atlas.Statistics.RasterizedThisFrame, Is.EqualTo(2));
        atlas.StartFrame();
        Assert.That(atlas.Statistics.RasterizedThisFrame, Is.Zero);
        Assert.That(atlas.Statistics.GlyphsCached, Is.EqualTo(2));
    }

    [Test]
    public void Write_TheStatistics_WritesOneObjectWithEveryFieldAReportShows()
    {
        var atlas = new GlyphAtlas(pageSize: 16, pageCount: 4, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out _);
        atlas.TryRasterize(Font, Size, G, _face, out _);
        using var stream = new MemoryStream();

        AtlasStatisticsJson.Write(atlas.Statistics, stream);

        using var read = JsonDocument.Parse(stream.ToArray());
        var fields = read.RootElement;
        Assert.That(fields.GetProperty("pages").GetInt32(), Is.EqualTo(2));
        Assert.That(fields.GetProperty("fractionUsed").GetDouble(), Is.EqualTo(200 / 512.0));
        Assert.That(fields.GetProperty("glyphsCached").GetInt32(), Is.EqualTo(2));
        Assert.That(fields.GetProperty("rasterizedThisFrame").GetInt32(), Is.EqualTo(2));
        Assert.That(fields.GetProperty("pending").GetInt32(), Is.Zero);
        Assert.That(fields.GetProperty("evicted").GetInt32(), Is.Zero);
        Assert.That(fields.GetProperty("refills").GetInt32(), Is.Zero);
    }

    [Test]
    public void Write_TheStatistics_NamesEveryFieldOnceAndNothingElse()
    {
        using var stream = new MemoryStream();

        AtlasStatisticsJson.Write(default, stream);

        using var read = JsonDocument.Parse(stream.ToArray());
        Assert.That(read.RootElement.EnumerateObject().Select(field => field.Name), Is.EqualTo(EveryField));
    }

    [Test]
    public void Write_ToNoStream_Throws() =>
        Assert.That(() => AtlasStatisticsJson.Write(default, (Stream)null!), Throws.ArgumentNullException);
}
