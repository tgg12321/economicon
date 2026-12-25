// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Render;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The state behind the mod's own widget kind (design principle 3): how warm one cell of the workshop floor
/// has grown, shown as a bar that fills with its warmth and the number written over it. <see
/// cref="WarmthBarType"/> measures it, draws it and answers the pointer for it. The bar reaches the engine's
/// text layout through the public API alone, so a widget kind the engine's own code can hold but a mod cannot
/// does not exist.
/// </summary>
public sealed class WarmthBar
{
    // A long's digits and its sign, which is every warmth the bar can be given.
    private const int MostDigits = 20;

    private readonly char[] _digits = new char[MostDigits];
    private readonly LaidOutGlyph[] _glyphs = new LaidOutGlyph[MostDigits];
    private readonly IFontFace _ownFace;
    private readonly long _warmest;

    private long _warmth;
    private bool _stale = true;

    /// <summary>
    /// A bar whose number is laid out in <paramref name="face"/> at <paramref name="pixelSize"/> and which is
    /// full at <paramref name="warmest"/>: the warmth the mod counts as its hottest, handed in rather than
    /// written into the widget, so the mod's content holds it (moddability rule).
    /// </summary>
    public WarmthBar(IFontFace face, int pixelSize, long warmest)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(warmest);

        _ownFace = face;
        Face = face;
        PixelSize = pixelSize;
        _warmest = warmest;
    }

    /// <summary>What the bar is painted where its warmth has not reached.</summary>
    public static Rgba Track => new(40, 40, 40, 255);

    /// <summary>What the warm part of the bar is painted.</summary>
    public static Rgba Fill => new(200, 120, 40, 255);

    /// <summary>The face the bar's number is laid out in.</summary>
    public IFontFace Face { get; private set; }

    /// <summary>How tall the bar's number is laid out, in pixels.</summary>
    public int PixelSize { get; }

    /// <summary>How warm the cell the bar stands for is, in whole degrees.</summary>
    public long Warmth
    {
        get => _warmth;
        set
        {
            if (value == _warmth)
            {
                return;
            }

            _warmth = value;
            _stale = true;
        }
    }

    /// <summary>The warmth the bar is full at, which the mod hands it rather than the widget holding it.</summary>
    public long Warmest => _warmest;

    /// <summary>What the layout measured the bar's number to be the last time it was laid out.</summary>
    public LaidOutText LaidOut { get; private set; }

    /// <summary>
    /// How much of a bar <paramref name="width"/> wide the warmth fills: never past the bar's end, however
    /// much warmer than its hottest the cell has grown.
    /// </summary>
    public int FilledWidth(int width) => (int)(Math.Clamp(_warmth, 0, _warmest) * width / _warmest);

    /// <summary>
    /// Warms the cell to the point <paramref name="along"/> units into a bar <paramref name="width"/> wide:
    /// the bar's left edge is no warmth and its right edge its hottest, which is how a click on the bar reads
    /// as a warmth.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> is not a positive width.</exception>
    public void WarmTo(int along, int width)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);

        Warmth = Math.Clamp(along, 0, width) * _warmest / width;
    }

    /// <summary>The glyphs of the number as the last layout placed them.</summary>
    internal ReadOnlySpan<LaidOutGlyph> Glyphs => _glyphs.AsSpan(0, LaidOut.GlyphCount);

    /// <summary>Whether the number has to be laid out again before the bar is drawn.</summary>
    internal bool Stale => _stale;

    internal void MakeStale() => _stale = true;

    /// <summary>
    /// Takes the face the screen is drawn in, or goes back to the bar's own where there is none: a theme may
    /// have brought another font, and glyphs named by the old one would draw as other letters.
    /// </summary>
    internal void DrawIn(IFontFace? face)
    {
        var drawnIn = face ?? _ownFace;
        if (!ReferenceEquals(drawnIn, Face))
        {
            Face = drawnIn;
            MakeStale();
        }
    }

    /// <summary>
    /// Lays the warmth out as digits inside <paramref name="wrapWidth"/>. Nothing is allocated: the digits
    /// and the glyphs are written into the buffers the bar was built with.
    /// </summary>
    internal void LayOut(int wrapWidth)
    {
        _ = _warmth.TryFormat(_digits, out var written, default, CultureInfo.InvariantCulture);
        LaidOut = TextLayout.Of(
            _digits.AsSpan(0, written), Face, PixelSize, Math.Max(1, wrapWidth), _glyphs);
        _stale = false;
    }
}
