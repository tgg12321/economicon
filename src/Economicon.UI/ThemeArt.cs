// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The font and the icon every style of a resolved theme is drawn with, looked up once when the theme
/// changes: a style's font ID becomes the number its face is read by and its icon ID the texture the renderer
/// loaded, so a frame reads both out of an array by the style number it already holds and never resolves an
/// ID. A style that names a font nothing registered, or an icon no pack holds, is a fault of the theme with
/// the pack, file and line of the style that named it, and leaves that style without the one it named.
/// </summary>
/// <remarks>
/// Built off the frame thread, beside the resolving step: it reads the packs to see that an icon's picture is
/// there and asks the renderer for a texture, which reads a file on the renderer's own loading thread.
/// </remarks>
public sealed class ThemeArt
{
    private readonly int[] _fonts;
    private readonly ArtTexture?[] _icons;

    private ThemeArt(int[] fonts, ArtTexture?[] icons)
    {
        _fonts = fonts;
        _icons = icons;
    }

    /// <summary>
    /// Looks up the font and the icon of every style of <paramref name="theme"/>.
    /// </summary>
    /// <param name="theme">The theme a host resolved, whose styles name the fonts and icons.</param>
    /// <param name="fonts">The fonts registered, in which a style's font ID is a number.</param>
    /// <param name="files">The load's packs, seen as files, which hold the icons' pictures.</param>
    /// <param name="icons">Where a texture of an icon's ID comes from.</param>
    /// <param name="faults">Where a style naming a font or an icon that is not there is reported.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static ThemeArt Of(
        ResolvedTheme theme,
        FontLibrary fonts,
        ContentLookup files,
        IconSource icons,
        ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(icons);
        ArgumentNullException.ThrowIfNull(faults);

        var numbers = new int[theme.Count];
        var textures = new ArtTexture?[theme.Count];
        for (var style = 0; style < theme.Count; style++)
        {
            numbers[style] = FontNumberOf(theme, style, fonts, faults);
            textures[style] = TextureOf(theme, style, files, icons, faults);
        }

        return new ThemeArt(numbers, textures);
    }

    /// <summary>
    /// The number the font of that style is drawn with, or <see cref="PackFontResult.NoFont"/> where the
    /// style names no font or names one nothing registered. An array read, safe to do per frame.
    /// </summary>
    /// <param name="style">A number <see cref="ResolvedTheme.StyleOf"/> answered.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="style"/> is no style of the theme.</exception>
    public int FontOf(int style)
    {
        ThrowIfNotAStyle(style);
        return _fonts[style];
    }

    /// <summary>
    /// The texture of that style's icon, or null where the style names no icon or names one no pack holds.
    /// An array read, safe to do per frame; whether its pixels have reached the GPU is
    /// <see cref="ArtTexture.IsReady"/>'s to say.
    /// </summary>
    /// <param name="style">A number <see cref="ResolvedTheme.StyleOf"/> answered.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="style"/> is no style of the theme.</exception>
    public ArtTexture? IconOf(int style)
    {
        ThrowIfNotAStyle(style);
        return _icons[style];
    }

    private static int FontNumberOf(
        ResolvedTheme theme, int style, FontLibrary fonts, ICollection<ContentError> faults)
    {
        if (theme.Style(style).Font is not { } font)
        {
            return PackFontResult.NoFont;
        }

        if (fonts.TryNumber(font, out var number))
        {
            return number;
        }

        faults.Add(Fault(
            theme,
            style,
            StyleField.Font,
            ContentErrorKind.MissingReference,
            font,
            $"names the font '{font}', and no font is registered under that ID"));
        return PackFontResult.NoFont;
    }

    private static ArtTexture? TextureOf(
        ResolvedTheme theme,
        int style,
        ContentLookup files,
        IconSource icons,
        ICollection<ContentError> faults)
    {
        if (theme.Style(style).Icon is not { } icon)
        {
            return null;
        }

        // The picture is looked for before a texture is asked for, because the renderer reads a file on a
        // thread of its own and a pack that holds no such picture must be a fault of the load, with the line
        // the style was written on, rather than a texture that quietly never draws.
        var path = PackArt.PathOf(icon);
        if (files.Find(path).Error is { } missing)
        {
            faults.Add(Fault(
                theme,
                style,
                StyleField.Icon,
                missing.Kind,
                icon,
                $"names the icon '{icon}', which is read from '{path}', and {missing.Message}"));
            return null;
        }

        return icons(icon);
    }

    private static ContentError Fault(
        ResolvedTheme theme,
        int style,
        StyleField field,
        ContentErrorKind kind,
        NamespacedId named,
        string what)
    {
        // The style that set the field is where the ID was written, which is the theme's own style or one of
        // a theme under it: the fault names that file and line and not the theme a host picked.
        var source = theme.SourceOf(style, field)!;
        return new ContentError(
            kind,
            ContentStage.Checks,
            source.Where,
            $"Style '{source.Id}' {what}.")
        {
            Ids = [named.ToString()],
        };
    }

    private void ThrowIfNotAStyle(int style)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(style);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(style, _fonts.Length);
    }
}
