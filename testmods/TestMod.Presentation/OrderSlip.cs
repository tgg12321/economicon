// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The state behind the mod's own typed-in widget kind (design principle 3): the slip a customer's order is
/// written on, one line of it, with the caret standing where the next character goes.
/// <see cref="OrderSlipType"/> measures it, draws it and answers the keyboard for it. The slip holds the
/// engine's own <see cref="EditableText"/> and lays it out through the engine's own text layout, both reached
/// through the public API alone, so a widget the player can type into that the engine's code can hold but a
/// mod cannot does not exist (goal.md of m5-keyboard-text-entry, <c>Moddability</c>).
/// </summary>
public sealed class OrderSlip
{
    private readonly LaidOutGlyph[] _glyphs;
    private readonly IFontFace _ownFace;

    private int _laidOutRevision = -1;
    private int _laidOutWidth = -1;

    /// <summary>
    /// A slip whose line is laid out in <paramref name="face"/> at <paramref name="pixelSize"/> and holds at
    /// most <paramref name="mostCharacters"/> of them, which is the room the mod keeps for it once and never
    /// grows.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A size or a length that cannot be laid out.</exception>
    public OrderSlip(IFontFace face, int pixelSize, int mostCharacters)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(mostCharacters);

        _ownFace = face;
        Face = face;
        PixelSize = pixelSize;
        Editable = new EditableText(mostCharacters);
        _glyphs = new LaidOutGlyph[mostCharacters];
    }

    /// <summary>What the slip is painted where nothing is written on it.</summary>
    public static Rgba Paper => new(60, 56, 48, 255);

    /// <summary>The order as it stands, which the keyboard edits and the layout reads.</summary>
    public EditableText Editable { get; }

    /// <summary>The face the slip's line is laid out in.</summary>
    public IFontFace Face { get; private set; }

    /// <summary>How tall the slip's line is laid out, in pixels.</summary>
    public int PixelSize { get; }

    /// <summary>What the layout measured the line to be the last time it was laid out.</summary>
    public LaidOutText LaidOut { get; private set; }

    /// <summary>The glyphs of the line as the last layout placed them.</summary>
    public ReadOnlySpan<LaidOutGlyph> Glyphs => _glyphs.AsSpan(0, LaidOut.GlyphCount);

    /// <summary>
    /// Whether the line has to be laid out again before the slip is drawn: the text has moved, or the slip
    /// is a different width than it was laid out for. The caret is read live, so moving it alone is nothing
    /// to the layout.
    /// </summary>
    public bool Stale(int width) => _laidOutRevision != Editable.Revision || _laidOutWidth != width;

    /// <summary>
    /// Takes the face the screen is drawn in, or goes back to the slip's own where there is none: a theme may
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
    /// Lays the order out inside <paramref name="width"/>. Nothing is allocated: the glyphs are written into
    /// the buffer the slip was built with.
    /// </summary>
    public void LayOut(int width)
    {
        LaidOut = TextLayout.Of(Editable.Text, Face, PixelSize, Math.Max(1, width), _glyphs);
        Editable.ScrollToShowTheCaret(Face, PixelSize, Math.Max(1, width));
        _laidOutRevision = Editable.Revision;
        _laidOutWidth = width;
    }

    /// <summary>Makes the line stale, so the next frame lays it out again whatever it holds.</summary>
    public void MakeStale() => _laidOutRevision = -1;
}
