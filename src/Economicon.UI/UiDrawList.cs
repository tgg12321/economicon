// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.CompilerServices;
using Economicon.Core;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// What a frame of UI draws, in draw order: first every quad, then every line, then every glyph run. The buffers are the
/// caller's, so a frame of drawing allocates nothing; each kind of item has its own buffer, so walking the
/// list is a tight loop per kind with no test on each item and a new kind costs no bytes on the old ones.
/// Every entry carries the clip it is drawn under and the texture it is drawn from as indices into
/// <see cref="Clips"/> and <see cref="Textures"/>, so a renderer reads both off the entry and neither is a
/// detail of the widget that wrote it.
/// </summary>
public sealed class UiDrawList
{
    /// <summary>The texture of an entry drawn in its tint alone, which is every solid quad.</summary>
    public const int NoTexture = 0;

    /// <summary>
    /// The texture of an entry whose pixels come from the glyph atlas. Which page of the atlas each glyph
    /// sits on is known only when it is drawn, so a run names the atlas and not one page of it.
    /// </summary>
    public const int GlyphPages = 1;

    /// <summary>
    /// The layer of everything a screen's own widgets draw, which is where a frame starts. Quads, lines and
    /// glyph runs of this layer are drawn in the drawer's order: the quads, then the lines, then the text.
    /// </summary>
    public const int TheScreen = 0;

    /// <summary>
    /// The layer of what a widget kind draws over the whole frame
    /// (<see cref="WidgetType.DrawnOverEverything"/>). The renderer draws a pass from the lowest key to the
    /// highest, so a note's own quad covers the lines of the chart it opened over and not only its quads.
    /// </summary>
    public const int OverTheWholeFrame = 1;

    private readonly DrawQuad[] _quads;
    private readonly DrawGlyphRun[] _glyphRuns;
    private readonly LaidOutGlyph[] _glyphs;
    private readonly DrawPolyline[] _polylines;
    private readonly Vector2[] _linePoints;

    // The ids the indices above stand for, in that order. Instance state and not static, so one process can
    // draw many worlds, and an array so that a kind of texture a mod brings costs one more entry.
    private readonly NamespacedId[] _textures = [new("engine:no-texture"), new("engine:glyph-pages")];

    private LaidOutRect[] _clips = new LaidOutRect[4];
    private int _clipCount;
    private int _clip;
    private int _clipLeft;
    private int _clipTop;
    private int _clipRight;
    private int _clipBottom;
    private int _sortKey;
    private int _quadCount;
    private int _glyphRunCount;
    private int _glyphCount;
    private int _polylineCount;
    private int _linePointCount;

    /// <summary>
    /// A list for a screen that draws no lines, which is every screen without a chart on it.
    /// </summary>
    /// <param name="quads">Where the quads go; its length is how many the frame can hold.</param>
    /// <param name="glyphRuns">Where the glyph runs go.</param>
    /// <param name="glyphs">Where the runs' glyphs go, which every run points into.</param>
    public UiDrawList(DrawQuad[] quads, DrawGlyphRun[] glyphRuns, LaidOutGlyph[] glyphs)
        : this(quads, glyphRuns, glyphs, [], [])
    {
    }

    /// <summary>A list that writes into these buffers, which stay the caller's to size and to keep.</summary>
    /// <param name="quads">Where the quads go; its length is how many the frame can hold.</param>
    /// <param name="glyphRuns">Where the glyph runs go.</param>
    /// <param name="glyphs">Where the runs' glyphs go, which every run points into.</param>
    /// <param name="polylines">Where the lines go.</param>
    /// <param name="linePoints">Where the lines' points go, which every line points into.</param>
    public UiDrawList(
        DrawQuad[] quads,
        DrawGlyphRun[] glyphRuns,
        LaidOutGlyph[] glyphs,
        DrawPolyline[] polylines,
        Vector2[] linePoints)
    {
        ArgumentNullException.ThrowIfNull(quads);
        ArgumentNullException.ThrowIfNull(glyphRuns);
        ArgumentNullException.ThrowIfNull(glyphs);
        ArgumentNullException.ThrowIfNull(polylines);
        ArgumentNullException.ThrowIfNull(linePoints);
        _quads = quads;
        _glyphRuns = glyphRuns;
        _glyphs = glyphs;
        _polylines = polylines;
        _linePoints = linePoints;
    }

    /// <summary>The quads this frame draws, in draw order, before any glyph run.</summary>
    public ReadOnlySpan<DrawQuad> Quads => _quads.AsSpan(0, _quadCount);

    /// <summary>The lines this frame draws, in draw order, over the quads and under every glyph run.</summary>
    public ReadOnlySpan<DrawPolyline> Polylines => _polylines.AsSpan(0, _polylineCount);

    /// <summary>
    /// The points the lines point into. A line's points are
    /// <c>LinePoints.Slice(line.FirstPoint, line.PointCount)</c>, in pixels of the target.
    /// </summary>
    public ReadOnlySpan<Vector2> LinePoints => _linePoints.AsSpan(0, _linePointCount);

    /// <summary>The glyph runs this frame draws, in draw order, over the quads and the lines.</summary>
    public ReadOnlySpan<DrawGlyphRun> GlyphRuns => _glyphRuns.AsSpan(0, _glyphRunCount);

    /// <summary>
    /// The glyphs the runs point into. A run's glyphs are
    /// <c>Glyphs.Slice(run.FirstGlyph, run.GlyphCount)</c>, placed from the run's own x and y.
    /// </summary>
    public ReadOnlySpan<LaidOutGlyph> Glyphs => _glyphs.AsSpan(0, _glyphCount);

    /// <summary>
    /// The clips the entries point into. The first is the area the frame draws into, which every entry
    /// written outside a scroll container is clipped to.
    /// </summary>
    public ReadOnlySpan<LaidOutRect> Clips => _clips.AsSpan(0, _clipCount);

    /// <summary>
    /// The textures the entries point into, by the id each is known by outside this run.
    /// <see cref="NoTexture"/> and <see cref="GlyphPages"/> index into this.
    /// </summary>
    public ReadOnlySpan<NamespacedId> Textures => _textures;

    /// <summary>
    /// Empties the list for the frame about to be drawn, keeping the buffers. Everything a frame draws is
    /// written after one call of this, so a tree writes each of its widgets into the same list.
    /// </summary>
    /// <param name="area">
    /// The area the frame draws into, in logical units. It is the clip the frame starts under: nothing
    /// outside it is written, however far a widget's own rectangle reaches.
    /// </param>
    public void StartFrame(LaidOutRect area)
    {
        _clips[0] = area;
        _clipCount = 1;
        _clip = 0;
        _sortKey = TheScreen;
        TakeTheClip(area);
        _quadCount = 0;
        _glyphRunCount = 0;
        _glyphCount = 0;
        _polylineCount = 0;
        _linePointCount = 0;
    }

    /// <summary>
    /// How many more quads this frame can hold. A widget kind asks before it writes: the add methods do not
    /// check, so a kind that writes past the room it has overruns the list.
    /// </summary>
    public int RoomForQuads => _quads.Length - _quadCount;

    /// <summary>How many more glyph runs this frame can hold, asked as <see cref="RoomForQuads"/> is.</summary>
    public int RoomForGlyphRuns => _glyphRuns.Length - _glyphRunCount;

    /// <summary>
    /// How many more glyphs this frame can hold, over all its runs, asked as <see cref="RoomForQuads"/> is.
    /// </summary>
    public int RoomForGlyphs => _glyphs.Length - _glyphCount;

    /// <summary>How many more lines this frame can hold, asked as <see cref="RoomForQuads"/> is.</summary>
    public int RoomForPolylines => _polylines.Length - _polylineCount;

    /// <summary>
    /// How many more line points this frame can hold, over all its lines, asked as
    /// <see cref="RoomForQuads"/> is.
    /// </summary>
    public int RoomForLinePoints => _linePoints.Length - _linePointCount;

    /// <summary>
    /// Makes the entries written next part of the layer drawn over the whole frame
    /// (<see cref="OverTheWholeFrame"/>). Nothing written before this is moved, and the frame stays in that
    /// layer until it is started again: the tree calls this once, where it begins the widgets whose kinds
    /// draw over everything.
    /// </summary>
    internal void DrawOverTheWholeFrame() => _sortKey = OverTheWholeFrame;

    /// <summary>
    /// Makes this the clip the entries written next are under, and answers nothing: whoever writes them has
    /// already worked out the area, which for a container inside another is the two clips intersected. A
    /// rectangle the list already holds is not added again, so a frame carries one clip per distinct area.
    /// </summary>
    internal void ClipTo(LaidOutRect clip)
    {
        for (var held = 0; held < _clipCount; held++)
        {
            if (_clips[held] == clip)
            {
                _clip = held;
                TakeTheClip(clip);
                return;
            }
        }

        if (_clipCount == _clips.Length)
        {
            Array.Resize(ref _clips, _clips.Length * 2);
        }

        _clips[_clipCount] = clip;
        _clip = _clipCount++;
        TakeTheClip(clip);
    }

    /// <summary>
    /// Adds a quad under the current clip, or drops it when the clip does not reach it at all. A quad that
    /// reaches out of its clip is written whole, for the renderer to cut at the clip's edge.
    /// </summary>
    /// <remarks>
    /// There is no room check here: a frame draws thousands of these, and the list a frame is given is sized
    /// by the screen that owns it. A widget kind checks <see cref="RoomForQuads"/> itself and throws naming
    /// what it needs, so a list too small for a screen says which widget found it so rather than failing on
    /// an array's bounds.
    /// </remarks>
    public void AddQuad(LaidOutRect rectangle, Rgba tint)
    {
        if (!TheClipReaches(rectangle))
        {
            return;
        }

        _quads[_quadCount++] = new DrawQuad(rectangle, tint, _clip, NoTexture, _sortKey);
    }

    /// <summary>
    /// Adds a line through these points under the current clip, copied into the list so that it holds
    /// everything the frame draws. A line is written whole, for the renderer to cut at the clip's edge: its
    /// points are in pixels and the clip is in logical units, so only the renderer, which draws both in the
    /// same units, can say which part of it the clip shows.
    /// </summary>
    /// <param name="points">Where the line goes, in pixels of the target, at least two of them.</param>
    /// <param name="width">How wide to draw it, in pixels.</param>
    /// <param name="tint">The colour to draw it in, alpha premultiplied.</param>
    /// <remarks>
    /// There is no room check here, for the reason <see cref="AddQuad"/> gives: the caller checks
    /// <see cref="RoomForPolylines"/> and <see cref="RoomForLinePoints"/> before it writes.
    /// </remarks>
    public void AddPolyline(ReadOnlySpan<Vector2> points, float width, Rgba tint)
    {
        points.CopyTo(_linePoints.AsSpan(_linePointCount));
        _polylines[_polylineCount++] =
            new DrawPolyline(_linePointCount, points.Length, width, tint, _clip, _sortKey);
        _linePointCount += points.Length;
    }

    /// <summary>
    /// Adds a run of a cell's glyphs, placed from the top left of the area it fills, and copied into the list
    /// so that it holds everything the frame draws and no buffer of a widget's own has to outlive the
    /// widget's next layout. A run the current clip does not reach is dropped, glyphs and all.
    /// </summary>
    /// <remarks>
    /// There is no room check here, for the reason <see cref="AddQuad"/> gives: the caller checks
    /// <see cref="RoomForGlyphRuns"/> and <see cref="RoomForGlyphs"/> before it writes. Inlined because a table
    /// writes a run a cell: a call each made a table-load frame about 1.15 times as long.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddGlyphRun(LaidOutRect area, int pixelSize, Rgba tint, ReadOnlySpan<LaidOutGlyph> glyphs)
    {
        if (!TheClipReaches(area))
        {
            return;
        }

        glyphs.CopyTo(_glyphs.AsSpan(_glyphCount));
        _glyphRuns[_glyphRunCount++] =
            new DrawGlyphRun(
                area.X, area.Y, _glyphCount, glyphs.Length, pixelSize, tint, _clip, GlyphPages, _sortKey);
        _glyphCount += glyphs.Length;
    }

    private void TakeTheClip(LaidOutRect clip)
    {
        _clipLeft = clip.X;
        _clipTop = clip.Y;
        _clipRight = clip.X + clip.Width;
        _clipBottom = clip.Y + clip.Height;
    }

    // Four comparisons against the current clip's edges, held as numbers rather than asked of
    // LaidOutRect.Overlaps, because this runs on every entry of every frame. Inlined for the same reason: as a
    // call it also had every quad built on the stack before it was copied into the list, and a table-load
    // frame took about 1.25 times as long.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TheClipReaches(LaidOutRect rectangle) =>
        rectangle.Width > 0
        && rectangle.Height > 0
        && rectangle.X < _clipRight
        && _clipLeft < rectangle.X + rectangle.Width
        && rectangle.Y < _clipBottom
        && _clipTop < rectangle.Y + rectangle.Height;

    /// <summary>Refuses to write into a list no frame has started, which would carry no clip at all.</summary>
    internal void ThrowIfNoFrameHasStarted()
    {
        if (_clipCount == 0)
        {
            throw new InvalidOperationException(
                $"This draw list has no frame to write into. Call {nameof(StartFrame)} first.");
        }
    }
}
