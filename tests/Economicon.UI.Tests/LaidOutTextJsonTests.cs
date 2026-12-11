// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A laid-out run read back from its JSON, so an agent can see what layout did without a window
/// (work/m4-text/goal.md, *Visibility*).
/// </summary>
public class LaidOutTextJsonTests
{
    private const int Size = 24;

    private readonly BoxFontFace _face = new();

    [Test]
    public void Write_ALaidOutRun_IsOneObjectHoldingItsLinesSizeCountsAndEveryPosition()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[8];
        var laidOut = TextLayout.Of("ab cd", _face, Size, 40, glyphs);
        using var output = new MemoryStream();

        LaidOutTextJson.Write(laidOut, glyphs[..laidOut.GlyphCount], output);

        using var read = JsonDocument.Parse(output.ToArray());
        var root = read.RootElement;
        Assert.That(root.GetProperty("pixelSize").GetInt32(), Is.EqualTo(Size));
        Assert.That(root.GetProperty("width").GetInt32(), Is.EqualTo(laidOut.Width));
        Assert.That(root.GetProperty("height").GetInt32(), Is.EqualTo(laidOut.Height));
        Assert.That(root.GetProperty("lines").GetInt32(), Is.EqualTo(2));
        Assert.That(root.GetProperty("glyphs").GetInt32(), Is.EqualTo(4));
        Assert.That(root.GetProperty("missingGlyphs").GetInt32(), Is.Zero);
        Assert.That(
            root.GetProperty("positions").EnumerateArray().Select(PositionOf).ToArray(),
            Is.EqualTo(new[] { (66, 0, 18), (67, 10, 18), (68, 0, 45), (69, 18, 45) }));
    }

    [Test]
    public void Write_TheEmptyString_IsAnObjectWithNoPositions()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[1];
        var laidOut = TextLayout.Of("", _face, Size, 40, glyphs);
        using var output = new MemoryStream();

        LaidOutTextJson.Write(laidOut, [], output);

        using var read = JsonDocument.Parse(output.ToArray());
        Assert.That(read.RootElement.GetProperty("lines").GetInt32(), Is.Zero);
        Assert.That(read.RootElement.GetProperty("positions").GetArrayLength(), Is.Zero);
        Assert.That(laidOut.GlyphCount, Is.Zero);
    }

    [Test]
    public void Write_FewerGlyphsThanTheRunCounted_ThrowsNamingBothCounts()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[8];
        var laidOut = TextLayout.Of("abc", _face, Size, 1000, glyphs);
        using var output = new MemoryStream();
        var tooFew = glyphs[..2].ToArray();

        var thrown = Assert.Throws<ArgumentException>(() => LaidOutTextJson.Write(laidOut, tooFew, output));

        Assert.That(thrown!.ParamName, Is.EqualTo("glyphs"));
        Assert.That(thrown.Message, Does.Contain("2").And.Contain("3"));
    }

    private static (int Glyph, int X, int Y) PositionOf(JsonElement position) => (
        position.GetProperty("glyph").GetInt32(),
        position.GetProperty("x").GetInt32(),
        position.GetProperty("y").GetInt32());
}
