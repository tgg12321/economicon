// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The clip rectangle and the texture every entry of a draw list carries. A renderer reads both off the entry,
/// so a clip is a rectangle on the list rather than something glyph drawing works out for itself, and a new
/// kind of entry needs no new way of saying what it is drawn from.
/// </summary>
public class DrawListEntryTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int RowWidth = 180;

    private static readonly LaidOutRect Frame = new(0, 0, RowWidth, 60);

    private static readonly string[] Header = ["Grain", "Iron", "Cloth"];

    private static readonly TableTints Tints = new(
        new Rgba(10, 20, 30, 255), new Rgba(40, 50, 60, 255), new Rgba(70, 80, 90, 255),
        new Rgba(100, 110, 120, 255),
        new Rgba(130, 140, 150, 255),
        new Rgba(160, 170, 180, 255),
        new Rgba(190, 200, 210, 255));

    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;

    [SetUp]
    public void SetUp()
    {
        var rows = new WrittenRows([Header]);
        _table = new TableWidget(rows, [80], RowHeight, new FixedAdvanceFontFace(), PixelSize);
        _tree = new WidgetTree();
        Trees.WithTable(_tree, _table);
        _list = new UiDrawList(new DrawQuad[32], new DrawGlyphRun[32], new LaidOutGlyph[512]);
        _tree.LayOut(Frame.Width, Frame.Height);
        _list.StartFrame(Frame);
        _table.WriteDrawList(_list, Tints);
    }

    /// <summary>
    /// The frame's own area is the first clip the list holds and the one its entries start under. A kind that
    /// cuts part of what it draws down further carries a clip inside that area and never outside it: a table
    /// draws each column's cells under a clip of that column.
    /// </summary>
    [Test]
    public void StartFrame_TheAreaAFrameDrawsInto_IsTheOneClipItsEntriesStartUnder()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_list.Clips[0], Is.EqualTo(Frame));
            Assert.That(ClipsOutsideTheFrame(), Is.Empty);
        });
    }

    [Test]
    public void WriteDrawList_TheQuadsOfATable_AreDrawnInTheirTintFromNoTexture()
    {
        Assert.That(TexturesOfTheQuads(), Is.All.EqualTo(new NamespacedId("engine:no-texture")));
    }

    [Test]
    public void WriteDrawList_TheGlyphRunsOfATable_AreDrawnFromTheGlyphPages()
    {
        Assert.That(TexturesOfTheGlyphRuns(), Is.All.EqualTo(new NamespacedId("engine:glyph-pages")));
    }

    /// <summary>The clips the entries carry that reach beyond the frame's own area, which must be none.</summary>
    private LaidOutRect[] ClipsOutsideTheFrame()
    {
        var outside = new List<LaidOutRect>();
        foreach (var quad in _list.Quads)
        {
            outside.Add(_list.Clips[quad.Clip]);
        }

        foreach (var run in _list.GlyphRuns)
        {
            outside.Add(_list.Clips[run.Clip]);
        }

        outside.RemoveAll(clip => clip.IntersectedWith(Frame) == clip);
        return [.. outside];
    }

    private NamespacedId[] TexturesOfTheQuads()
    {
        var textures = new List<NamespacedId>();
        foreach (var quad in _list.Quads)
        {
            textures.Add(_list.Textures[quad.Texture]);
        }

        return [.. textures];
    }

    private NamespacedId[] TexturesOfTheGlyphRuns()
    {
        var textures = new List<NamespacedId>();
        foreach (var run in _list.GlyphRuns)
        {
            textures.Add(_list.Textures[run.Texture]);
        }

        return [.. textures];
    }
}
