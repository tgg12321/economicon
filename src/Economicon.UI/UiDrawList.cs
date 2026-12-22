// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// What a frame of UI draws, in draw order: first every quad, then every glyph run. The buffers are the
/// caller's, so a frame of drawing allocates nothing; each kind of item has its own buffer, so walking the
/// list is a tight loop per kind with no test on each item and a new kind costs no bytes on the old ones.
/// </summary>
public sealed class UiDrawList
{
    private readonly DrawQuad[] _quads;
    private readonly DrawGlyphRun[] _glyphRuns;
    private readonly LaidOutGlyph[] _glyphs;
    private int _quadCount;
    private int _glyphRunCount;
    private int _glyphCount;

    /// <summary>A list that writes into these buffers, which stay the caller's to size and to keep.</summary>
    /// <param name="quads">Where the quads go; its length is how many the frame can hold.</param>
    /// <param name="glyphRuns">Where the glyph runs go.</param>
    /// <param name="glyphs">Where the runs' glyphs go, which every run points into.</param>
    public UiDrawList(DrawQuad[] quads, DrawGlyphRun[] glyphRuns, LaidOutGlyph[] glyphs)
    {
        ArgumentNullException.ThrowIfNull(quads);
        ArgumentNullException.ThrowIfNull(glyphRuns);
        ArgumentNullException.ThrowIfNull(glyphs);
        _quads = quads;
        _glyphRuns = glyphRuns;
        _glyphs = glyphs;
    }

    /// <summary>The quads this frame draws, in draw order, before any glyph run.</summary>
    public ReadOnlySpan<DrawQuad> Quads => _quads.AsSpan(0, _quadCount);

    /// <summary>The glyph runs this frame draws, in draw order, over the quads.</summary>
    public ReadOnlySpan<DrawGlyphRun> GlyphRuns => _glyphRuns.AsSpan(0, _glyphRunCount);

    /// <summary>
    /// The glyphs the runs point into. A run's glyphs are
    /// <c>Glyphs.Slice(run.FirstGlyph, run.GlyphCount)</c>, placed from the run's own x and y.
    /// </summary>
    public ReadOnlySpan<LaidOutGlyph> Glyphs => _glyphs.AsSpan(0, _glyphCount);

    /// <summary>
    /// Empties the list for the frame about to be drawn, keeping the buffers. Everything a frame draws is
    /// written after one call of this, so a tree writes each of its widgets into the same list.
    /// </summary>
    public void StartFrame()
    {
        _quadCount = 0;
        _glyphRunCount = 0;
        _glyphCount = 0;
    }

    /// <summary>How many more quads this frame can hold.</summary>
    internal int RoomForQuads => _quads.Length - _quadCount;

    /// <summary>How many more glyph runs this frame can hold.</summary>
    internal int RoomForGlyphRuns => _glyphRuns.Length - _glyphRunCount;

    /// <summary>How many more glyphs this frame can hold, over all its runs.</summary>
    internal int RoomForGlyphs => _glyphs.Length - _glyphCount;

    internal void AddQuad(LaidOutRect rectangle, Rgba tint) =>
        _quads[_quadCount++] = new DrawQuad(rectangle, tint);

    /// <summary>
    /// Adds a run of a cell's glyphs, copied into the list so that it holds everything the frame draws and
    /// no buffer of a widget's own has to outlive the widget's next layout.
    /// </summary>
    internal void AddGlyphRun(int x, int y, int pixelSize, Rgba tint, ReadOnlySpan<LaidOutGlyph> glyphs)
    {
        glyphs.CopyTo(_glyphs.AsSpan(_glyphCount));
        _glyphRuns[_glyphRunCount++] = new DrawGlyphRun(x, y, _glyphCount, glyphs.Length, pixelSize, tint);
        _glyphCount += glyphs.Length;
    }
}
