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
    /// styles name, and what the screens show besides. Off the frame thread, and once per switch.
    /// </summary>
    private GlyphToWarm[] GlyphsOf(PresentationSet set, UiScale scale, ShownText shown)
    {
        var wordings = CharactersOf(set.Language);
        var wanted = new WantedGlyphs();
        var fonts = new SortedSet<int>();
        for (var style = 0; style < set.Theme.Count; style++)
        {
            var font = set.Art.FontOf(style);
            if (font == PackFontResult.NoFont)
            {
                continue;
            }

            fonts.Add(font);

            // A style with no size draws its text at the widget's own, which only a widget knows: that size
            // is warmed below, for the screens the switch was given.
            if (set.Theme.Style(style).FontSize is { } size)
            {
                wanted.Add(font, scale.PixelsOf(size), wordings);
            }
        }

        foreach (var (run, characters) in shown.Characters)
        {
            var size = SizeOf(run, set.Theme);

            // A screen is drawn in one font, which the host picks out of the theme's, so text is warmed in
            // each the theme names: one, for every theme but one that names a font per kind.
            foreach (var font in fonts)
            {
                wanted.Add(font, size, wordings);
                wanted.Add(font, size, characters);
            }
        }

        return wanted.ToArray();
    }

    // The size a widget lays its text out at under that theme, which is the size it asks the atlas for
    // whatever scale the screen is drawn at.
    private static int SizeOf(ShownText.ShownRun run, ResolvedTheme theme) =>
        run.TheStyleSizesIt
            ? theme.Style(theme.StyleOf(run.Kind, run.StyleClass)).FontSize ?? run.OwnPixelSize
            : run.OwnPixelSize;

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

    /// <summary>The glyphs a load found the new set needs, each once and in the order it was found.</summary>
    private sealed class WantedGlyphs
    {
        private readonly List<GlyphToWarm> _glyphs = [];
        private readonly HashSet<GlyphToWarm> _already = [];

        internal void Add(int font, int pixelSize, IEnumerable<int> characters)
        {
            var size = GlyphAtlas.PixelSizeFor(pixelSize);
            foreach (var character in characters)
            {
                var glyph = new GlyphToWarm(font, size, character);
                if (_already.Add(glyph))
                {
                    _glyphs.Add(glyph);
                }
            }
        }

        internal GlyphToWarm[] ToArray() => [.. _glyphs];
    }
}
