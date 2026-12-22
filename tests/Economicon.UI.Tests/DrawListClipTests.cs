// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Clipping as the draw list does it. Whoever writes an entry says which clip it is under, and the list
/// itself drops what that clip does not reach, so "outside a clip is never drawn" holds for every kind of
/// entry and for every widget, in one place.
/// </summary>
public class DrawListClipTests
{
    private const int PixelSize = 6;

    private static readonly LaidOutRect Frame = new(0, 0, 100, 100);
    private static readonly LaidOutRect Inside = new(0, 0, 100, 40);
    private static readonly Rgba Tint = new(10, 20, 30, 255);
    private static readonly LaidOutGlyph[] Glyphs = [new(0, 0, 0)];

    private UiDrawList _list = null!;

    [SetUp]
    public void SetUp()
    {
        _list = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[8]);
        _list.StartFrame(Frame);
    }

    [Test]
    public void ClipTo_ARectangleInsideTheFrame_IsWhatTheEntriesAfterItCarry()
    {
        _list.ClipTo(Inside);
        _list.AddQuad(new LaidOutRect(0, 0, 10, 10), Tint);

        Assert.Multiple(() =>
        {
            Assert.That(_list.Clips.ToArray(), Is.EqualTo(new[] { Frame, Inside }));
            Assert.That(_list.Clips[_list.Quads[0].Clip], Is.EqualTo(Inside));
        });
    }

    [Test]
    public void ClipTo_ARectangleTheListAlreadyHas_PointsAtTheOneItHas()
    {
        _list.ClipTo(Inside);
        _list.ClipTo(Frame);
        _list.ClipTo(Inside);
        _list.AddQuad(new LaidOutRect(0, 0, 10, 10), Tint);

        Assert.Multiple(() =>
        {
            Assert.That(_list.Clips.ToArray(), Is.EqualTo(new[] { Frame, Inside }));
            Assert.That(_list.Quads[0].Clip, Is.EqualTo(1));
        });
    }

    [Test]
    public void ClipTo_MoreClipsThanTheListStartedWith_HoldsThemAll()
    {
        for (var row = 0; row < 8; row++)
        {
            _list.ClipTo(new LaidOutRect(0, row, 100, 1));
        }

        Assert.That(_list.Clips.Length, Is.EqualTo(9));
    }

    [Test]
    public void AddQuad_AQuadTheClipDoesNotReach_IsNotWritten()
    {
        _list.ClipTo(Inside);

        _list.AddQuad(new LaidOutRect(0, 40, 100, 20), Tint);

        Assert.That(_list.Quads.Length, Is.Zero);
    }

    [Test]
    public void AddQuad_AQuadThatReachesOutOfTheClip_IsWrittenWholeForTheRendererToCut()
    {
        _list.ClipTo(Inside);

        _list.AddQuad(new LaidOutRect(0, 30, 100, 20), Tint);

        Assert.That(_list.Quads[0].Rectangle, Is.EqualTo(new LaidOutRect(0, 30, 100, 20)));
    }

    [Test]
    public void AddGlyphRun_ARunTheClipDoesNotReach_IsNeitherWrittenNorCopiedIn()
    {
        _list.ClipTo(Inside);

        _list.AddGlyphRun(new LaidOutRect(0, 40, 100, 20), PixelSize, Tint, Glyphs);

        Assert.Multiple(() =>
        {
            Assert.That(_list.GlyphRuns.Length, Is.Zero);
            Assert.That(_list.Glyphs.Length, Is.Zero);
        });
    }

    [Test]
    public void AddGlyphRun_ARunTheClipReaches_IsWrittenUnderIt()
    {
        _list.ClipTo(Inside);

        _list.AddGlyphRun(new LaidOutRect(0, 20, 100, 20), PixelSize, Tint, Glyphs);

        Assert.That(_list.Clips[_list.GlyphRuns[0].Clip], Is.EqualTo(Inside));
    }

    [Test]
    public void StartFrame_AFrameAfterOneWithClipsOfItsOwn_StartsFromTheFrameAlone()
    {
        _list.ClipTo(Inside);
        _list.AddQuad(new LaidOutRect(0, 0, 10, 10), Tint);

        _list.StartFrame(Frame);

        Assert.That(_list.Clips.ToArray(), Is.EqualTo(new[] { Frame }));
    }
}
