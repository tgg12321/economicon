// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Layout runs on the frame thread for every string on screen, so it must allocate nothing in steady state
/// (design section 9). The fixture runs on its own, because an exact byte count needs a worker NUnit is not
/// running other fixtures on.
/// </summary>
[NonParallelizable]
public class TextLayoutAllocationTests
{
    private const int Size = 24;

    // Long enough to wrap several times and to move words between lines, with spaces at wrap points and a
    // word that cannot fit the width, so every path layout takes is on the measurement.
    private const string Paragraph =
        "The quick brown fox jumps over the lazy dog,  and keeps on jumping\nover "
        + "aninterminablylongunbrokenword until it stops.";

    private readonly BoxFontFace _face = new();

    [Test]
    public void Of_RunAgainAfterWarmUp_AllocatesNothing()
    {
        var glyphs = new LaidOutGlyph[Paragraph.Length];
        var lines = 0;

        var bytes = Allocation.Measure(
            4, 64, _ => lines += TextLayout.Of(Paragraph, _face, Size, 180, glyphs).Lines);

        Assert.That(bytes, Is.Zero);
        Assert.That(lines, Is.GreaterThan(64), "the runs laid the paragraph out over more than one line each");
    }
}
