// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// A <see cref="BoxFontFace"/> that records which thread rasterized each glyph, and can be held on the
/// glyphs it is asked for, so a test can see what the frame thread does while a glyph is being rasterized.
/// </summary>
internal sealed class WatchedFontFace : IFontFace
{
    private static readonly TimeSpan GivingUp = TimeSpan.FromSeconds(10);

    private readonly BoxFontFace _face = new();
    private readonly object _gate = new();
    private readonly List<int> _threads = [];
    private bool _holding;
    private bool _held;

    public int MissingGlyph => _face.MissingGlyph;

    /// <summary>The thread of every glyph rasterized, in the order they were rasterized.</summary>
    public IReadOnlyList<int> RasterizingThreads
    {
        get
        {
            lock (_gate)
            {
                return [.. _threads];
            }
        }
    }

    public FontMetrics Metrics(int pixelSize) => _face.Metrics(pixelSize);

    public int GlyphFor(int codePoint) => _face.GlyphFor(codePoint);

    public GlyphMetrics MetricsOf(int glyph, int pixelSize) => _face.MetricsOf(glyph, pixelSize);

    public int Kerning(int previousGlyph, int glyph, int pixelSize) =>
        _face.Kerning(previousGlyph, glyph, pixelSize);

    /// <summary>Holds every glyph from now on inside <see cref="Rasterize"/> until <see cref="Release"/>.</summary>
    public void Hold()
    {
        lock (_gate)
        {
            _holding = true;
        }
    }

    /// <summary>Waits until a glyph is being rasterized and held inside the face.</summary>
    public void WaitUntilHolding()
    {
        lock (_gate)
        {
            while (!_held)
            {
                if (!Monitor.Wait(_gate, GivingUp))
                {
                    throw new TimeoutException("Nothing was rasterized while the face was held.");
                }
            }
        }
    }

    public void Release()
    {
        lock (_gate)
        {
            _holding = false;
            Monitor.PulseAll(_gate);
        }
    }

    public void Rasterize(int glyph, int pixelSize, Span<byte> coverage, int stride)
    {
        lock (_gate)
        {
            _held = true;
            Monitor.PulseAll(_gate);
            while (_holding)
            {
                if (!Monitor.Wait(_gate, GivingUp))
                {
                    throw new TimeoutException("The face was never released.");
                }
            }

            _threads.Add(Environment.CurrentManagedThreadId);
        }

        _face.Rasterize(glyph, pixelSize, coverage, stride);
    }
}
