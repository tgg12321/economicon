// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The lines of a draw list: a layer of its own between the quads and the glyph runs, each line a slice of
/// one shared buffer of points, so a chart's series reach the renderer as one batch drawn over the grid and
/// under the labels.
/// </summary>
internal sealed class DrawListPolylineTests
{
    private static readonly LaidOutRect Frame = new(0, 0, 64, 48);

    private static readonly Rgba Ink = new(10, 20, 30, 255);
    private static readonly Rgba OtherInk = new(40, 50, 60, 255);

    private UiDrawList _list = null!;

    [SetUp]
    public void SetUp()
    {
        _list = new UiDrawList(
            new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[64], new DrawPolyline[4], new Vector2[16]);
        _list.StartFrame(Frame);
    }

    [Test]
    public void AddPolyline_OneLine_WritesItsPointsWidthAndTintUnderTheFramesClip()
    {
        _list.AddPolyline([new Vector2(1, 2), new Vector2(3, 4), new Vector2(5, 6)], 2.5f, Ink);

        Assert.Multiple(() =>
        {
            Assert.That(_list.Polylines.ToArray(), Is.EqualTo(new DrawPolyline[] { new(0, 3, 2.5f, Ink, 0, UiDrawList.TheScreen) }));
            Assert.That(
                _list.LinePoints.ToArray(),
                Is.EqualTo(new[] { new Vector2(1, 2), new Vector2(3, 4), new Vector2(5, 6) }));
        });
    }

    [Test]
    public void AddPolyline_ASecondLine_PointsIntoTheBufferAfterTheFirst()
    {
        _list.AddPolyline([new Vector2(1, 2), new Vector2(3, 4)], 1f, Ink);

        _list.AddPolyline([new Vector2(5, 6), new Vector2(7, 8), new Vector2(9, 10)], 4f, OtherInk);

        Assert.That(
            _list.Polylines.ToArray(),
            Is.EqualTo(new DrawPolyline[] { new(0, 2, 1f, Ink, 0, UiDrawList.TheScreen), new(2, 3, 4f, OtherInk, 0, UiDrawList.TheScreen) }));
    }

    [Test]
    public void StartFrame_AFrameAfterOneThatDrewLines_WritesOverThem()
    {
        _list.AddPolyline([new Vector2(1, 2), new Vector2(3, 4)], 1f, Ink);

        _list.StartFrame(Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_list.Polylines.Length, Is.Zero);
            Assert.That(_list.LinePoints.Length, Is.Zero);
            Assert.That(_list.RoomForPolylines, Is.EqualTo(4));
            Assert.That(_list.RoomForLinePoints, Is.EqualTo(16));
        });
    }

    [Test]
    public void AddPolyline_UnderAClipOfItsOwn_CarriesThatClipAndLeavesTheQuadsUnderTheirs()
    {
        var plot = new LaidOutRect(4, 4, 16, 16);
        _list.AddQuad(Frame, Ink);

        _list.ClipTo(plot);
        _list.AddPolyline([new Vector2(1, 2), new Vector2(3, 4)], 1f, Ink);

        Assert.Multiple(() =>
        {
            Assert.That(_list.Clips.ToArray(), Is.EqualTo(new[] { Frame, plot }));
            Assert.That(_list.Quads[0].Clip, Is.Zero);
            Assert.That(_list.Polylines[0].Clip, Is.EqualTo(1));
        });
    }

    [Test]
    public void Polylines_AListBuiltWithoutLineBuffers_HasNoRoomForAny()
    {
        var withoutLines = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[64]);
        withoutLines.StartFrame(Frame);

        Assert.Multiple(() =>
        {
            Assert.That(withoutLines.RoomForPolylines, Is.Zero);
            Assert.That(withoutLines.RoomForLinePoints, Is.Zero);
        });
    }
}
