// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One square page of 8-bit coverage, and the skyline that says where the next glyph goes on it.
/// </summary>
/// <remarks>
/// The packing is Skyline Bottom-Left: each node is a horizontal span of the page's filled profile, a
/// rectangle rests on the highest span it covers, and of all the places it could rest the one whose top edge
/// ends up lowest wins, narrowest span first on a tie. The spike behind the choice is in
/// work/m4-text/progress.md (T4): on glyph sets of mixed sizes it placed a third more glyphs than a row
/// packer at 90% occupancy against 67%, and it is twenty times faster than the best-fit heuristic that
/// weighs wasted area, which packed no better here. The page's bytes are allocated when a glyph first lands
/// on it, so an atlas sized for the worst case costs nothing for the pages a run never opens.
/// </remarks>
internal sealed class AtlasPage
{
    private readonly int _size;

    // The spans partition the page's width and each one is at least a pixel wide, so there are never more
    // than _size of them; one more is held for the moment a new span is inserted before the spans it
    // overlaps are shrunk away. So the arrays are never grown and reserving a glyph never allocates.
    private readonly int[] _spanX;
    private readonly int[] _spanY;
    private readonly int[] _spanWidth;

    private byte[]? _coverage;
    private int _spans;

    public AtlasPage(int size)
    {
        _size = size;
        _spanX = new int[size + 2];
        _spanY = new int[size + 2];
        _spanWidth = new int[size + 2];
        _spanWidth[0] = size;
        _spans = 1;
    }

    /// <summary>The pixels every glyph on this page has reserved, its padding counted in.</summary>
    public long ReservedArea { get; private set; }

    /// <summary>Whether any glyph has landed on this page.</summary>
    public bool InUse => ReservedArea > 0;

    /// <summary>The page's coverage, or nothing where no glyph has landed on it yet.</summary>
    public ReadOnlySpan<byte> Coverage => _coverage;

    /// <summary>
    /// Takes a rectangle of the page for a glyph and its padding, at the place that leaves the page's
    /// profile lowest, and answers where the rectangle starts.
    /// </summary>
    public bool TryReserve(int width, int height, out int x, out int y)
    {
        var lowestTop = int.MaxValue;
        var narrowest = int.MaxValue;
        var span = -1;
        var restingY = 0;
        for (var i = 0; i < _spans; i++)
        {
            var resting = RestingY(i, width);
            if (resting < 0 || resting + height > _size)
            {
                continue;
            }

            if (resting + height < lowestTop
                || (resting + height == lowestTop && _spanWidth[i] < narrowest))
            {
                lowestTop = resting + height;
                narrowest = _spanWidth[i];
                span = i;
                restingY = resting;
            }
        }

        if (span < 0)
        {
            x = 0;
            y = 0;
            return false;
        }

        x = _spanX[span];
        y = restingY;
        Raise(span, x, restingY + height, width);
        ReservedArea += width * (long)height;
        _coverage ??= new byte[_size * _size];
        return true;
    }

    /// <summary>
    /// Empties the page: no glyph is on it and none of its pixels is covered. It keeps the bytes it has
    /// taken, so an atlas being filled a second time does not pay for them again.
    /// </summary>
    public void Clear()
    {
        _coverage?.AsSpan().Clear();
        _spanX[0] = 0;
        _spanY[0] = 0;
        _spanWidth[0] = _size;
        _spans = 1;
        ReservedArea = 0;
    }

    /// <summary>The page's coverage from one pixel on, for a rasterizer to write a glyph into.</summary>
    public Span<byte> From(int x, int y) => _coverage.AsSpan((y * _size) + x);

    /// <summary>
    /// The lowest the top of a rectangle this wide can rest when its left edge is span
    /// <paramref name="span"/>'s, or -1 where it would run off the page.
    /// </summary>
    private int RestingY(int span, int width)
    {
        if (_spanX[span] + width > _size)
        {
            return -1;
        }

        var y = 0;
        var left = width;
        for (var i = span; left > 0; i++)
        {
            y = Math.Max(y, _spanY[i]);
            left -= _spanWidth[i];
        }

        return y;
    }

    /// <summary>Raises the profile over the rectangle just taken, and tidies the spans it covered.</summary>
    private void Raise(int span, int x, int top, int width)
    {
        Insert(span, x, top, width);
        for (var i = span + 1; i < _spans; i++)
        {
            var covered = _spanX[i - 1] + _spanWidth[i - 1] - _spanX[i];
            if (covered <= 0)
            {
                break;
            }

            _spanX[i] += covered;
            _spanWidth[i] -= covered;
            if (_spanWidth[i] > 0)
            {
                break;
            }

            Remove(i);
            i--;
        }

        // Two spans at one height are one span, and merging them is what keeps the count under the page's
        // width however many glyphs land on it.
        for (var i = 0; i < _spans - 1; i++)
        {
            if (_spanY[i] == _spanY[i + 1])
            {
                _spanWidth[i] += _spanWidth[i + 1];
                Remove(i + 1);
                i--;
            }
        }
    }

    private void Insert(int at, int x, int y, int width)
    {
        for (var i = _spans; i > at; i--)
        {
            _spanX[i] = _spanX[i - 1];
            _spanY[i] = _spanY[i - 1];
            _spanWidth[i] = _spanWidth[i - 1];
        }

        _spanX[at] = x;
        _spanY[at] = y;
        _spanWidth[at] = width;
        _spans++;
    }

    private void Remove(int at)
    {
        for (var i = at; i < _spans - 1; i++)
        {
            _spanX[i] = _spanX[i + 1];
            _spanY[i] = _spanY[i + 1];
            _spanWidth[i] = _spanWidth[i + 1];
        }

        _spans--;
    }
}
