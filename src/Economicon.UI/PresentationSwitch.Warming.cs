// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// Warming the glyphs a new look and wording will draw with, so the set can be put in use in one frame with
/// nothing missing. The list is worked out off the frame thread, right after the load; the frame thread walks
/// it and asks the supply for what the atlas does not hold yet, a bounded share of the intake per frame.
/// </summary>
public sealed partial class PresentationSwitch
{
    /// <summary>
    /// One glyph a new set will draw, as the load can name it: the character, not the glyph the font draws
    /// for it. Turning a character into a glyph reads the font file, and that is the frame thread's to do
    /// here, because that is the thread that already does it while it lays text out
    /// (<see cref="TextLayout"/>); a third thread on one face is not something a face promises.
    /// </summary>
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct GlyphToWarm(int Font, int PixelSize, int CodePoint);

    /// <summary>
    /// Every glyph the new set will draw: each character of the wordings it reads, at each font and size its
    /// styles name. Off the frame thread, and once per switch.
    /// </summary>
    private GlyphToWarm[] GlyphsOf(PresentationSet set, UiScale scale)
    {
        var characters = CharactersOf(set.Language);
        var wanted = new List<GlyphToWarm>();
        var already = new HashSet<GlyphToWarm>();
        for (var style = 0; style < set.Theme.Count; style++)
        {
            var font = set.Art.FontOf(style);

            // A style with no font of its own, or no size, draws its text with the widget's own defaults,
            // which only a widget knows: there is nothing here to warm it at.
            if (font == PackFontResult.NoFont || set.Theme.Style(style).FontSize is not { } size)
            {
                continue;
            }

            var pixelSize = GlyphAtlas.PixelSizeFor(scale.PixelsOf(size));
            foreach (var character in characters)
            {
                var glyph = new GlyphToWarm(font, pixelSize, character);
                if (already.Add(glyph))
                {
                    wanted.Add(glyph);
                }
            }
        }

        return [.. wanted];
    }

    /// <summary>
    /// The characters the wordings of that language hold, and those of the language it falls back to, since a
    /// text the new language leaves out is drawn in the default language's words. A wording's placeholder
    /// names are counted in with its own characters: they are a handful of letters the font has anyway, and
    /// leaving them out would cost a second parse of every wording.
    /// </summary>
    private int[] CharactersOf(string language)
    {
        var fallback = _texts.DefaultLanguage;
        var characters = new SortedSet<int>();
        foreach (var text in _texts.Texts)
        {
            if (!string.Equals(text.Language, language, StringComparison.Ordinal)
                && !string.Equals(text.Language, fallback, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var rune in text.Value.EnumerateRunes())
            {
                characters.Add(rune.Value);
            }
        }

        return [.. characters];
    }

    /// <summary>
    /// Asks for this frame's share of the glyphs that are not in the atlas yet and answers whether every
    /// glyph of the set is there. Walking the ones already warmed costs a lookup each and asks for nothing,
    /// so a refill that throws them out is noticed in the next frame and they are asked for again.
    /// </summary>
    private bool WarmThisFramesShare()
    {
        var asked = 0;
        var warmed = 0;
        foreach (var want in _toWarm)
        {
            if (asked == GlyphsAskedPerWarmingFrame)
            {
                Volatile.Write(ref _glyphsWarmed, warmed);
                return false;
            }

            // A font the loading has not read yet has no face to ask a character of. It counts against this
            // frame's share, so a set whose font never arrives is not walked again and again for nothing.
            if (!_fonts.TryFace(want.Font, out var face))
            {
                asked++;
                continue;
            }

            if (_glyphs.TryGet(want.Font, want.PixelSize, face.GlyphFor(want.CodePoint), out _))
            {
                warmed++;
                continue;
            }

            asked++;
        }

        Volatile.Write(ref _glyphsWarmed, warmed);
        return warmed == _toWarm.Length;
    }
}
