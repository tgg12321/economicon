// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.DrivenHost;
using NUnit.Framework;

namespace Mercator.Cli.Tests;

/// <summary>
/// The boundary of the face the table scenarios measure with: it answers for metrics, which is all a table
/// asks of a face, and refuses to draw a glyph rather than hand back pixels nothing measured.
/// </summary>
[TestFixture]
internal sealed class FixedAdvanceFaceTests
{
    private const int PixelSize = 8;

    [Test]
    public void Metrics_TheFaceTheTableScenariosMeasureWith_AdvancesEveryGlyphTheSame()
    {
        var face = new FixedAdvanceFace();

        var first = face.MetricsOf(face.GlyphFor('W'), PixelSize);
        var second = face.MetricsOf(face.GlyphFor('i'), PixelSize);

        Assert.Multiple(() =>
        {
            Assert.That(first.Advance, Is.EqualTo(second.Advance));
            Assert.That(face.Metrics(PixelSize).Ascent, Is.GreaterThan(0));
        });
    }

    [Test]
    public void Rasterize_TheFaceTheTableScenariosMeasureWith_RefusesToDrawAGlyph()
    {
        var face = new FixedAdvanceFace();
        var coverage = new byte[PixelSize * PixelSize];

        Assert.That(
            () => face.Rasterize(face.GlyphFor('W'), PixelSize, coverage, PixelSize),
            Throws.TypeOf<NotSupportedException>());
    }
}
