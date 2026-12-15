// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The JSON of one frame's text drawing. Without it an agent cannot see why text on screen is not what it
/// expected, or find the atlas pictures the drawing wrote.
/// </summary>
public class TextFrameReportJsonTests
{
    private static readonly string[] EveryField =
        ["glyphsDrawn", "glyphsPending", "pagesWaitingForTheGpu", "atlas", "atlasPages"];

    private static AtlasStatistics Statistics => new(
        Pages: 2,
        FractionUsed: 0.25,
        GlyphsCached: 9,
        RasterizedThisFrame: 3,
        Pending: 2,
        Evicted: 1,
        Refills: 1);

    [Test]
    public void Write_AFrameOfText_CarriesItsCountsTheAtlasStatisticsAndThePagesWritten()
    {
        string[] pages = ["runs/atlas-page-0.png", "runs/atlas-page-1.png"];
        var report = new TextFrameReport(
            GlyphsDrawn: 7, GlyphsPending: 2, PagesWaitingForTheGpu: 1, Statistics, pages);

        using var document = Written(report);

        var written = document.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(written.EnumerateObject().Select(field => field.Name), Is.EqualTo(EveryField));
            Assert.That(written.GetProperty("glyphsDrawn").GetInt32(), Is.EqualTo(7));
            Assert.That(written.GetProperty("glyphsPending").GetInt32(), Is.EqualTo(2));
            Assert.That(written.GetProperty("pagesWaitingForTheGpu").GetInt32(), Is.EqualTo(1));
            Assert.That(written.GetProperty("atlas").GetProperty("pages").GetInt32(), Is.EqualTo(2));
            Assert.That(written.GetProperty("atlas").GetProperty("glyphsCached").GetInt32(), Is.EqualTo(9));
            Assert.That(written.GetProperty("atlas").GetProperty("refills").GetInt32(), Is.EqualTo(1));
            Assert.That(
                written.GetProperty("atlasPages").EnumerateArray().Select(path => path.GetString()),
                Is.EqualTo(pages));
        });
    }

    [Test]
    public void Write_AFrameThatWroteNoPage_CarriesAnEmptyListOfPages()
    {
        var report = new TextFrameReport(
            GlyphsDrawn: 1, GlyphsPending: 0, PagesWaitingForTheGpu: 0, Statistics, default);

        using var document = Written(report);

        Assert.That(document.RootElement.GetProperty("atlasPages").GetArrayLength(), Is.Zero);
    }

    [Test]
    public void Write_ToNoStream_Throws() =>
        Assert.That(
            () => TextFrameReportJson.Write(default, null!),
            Throws.ArgumentNullException);

    private static JsonDocument Written(TextFrameReport report)
    {
        using var stream = new MemoryStream();

        TextFrameReportJson.Write(report, stream);

        return JsonDocument.Parse(stream.ToArray());
    }
}
