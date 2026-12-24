// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The loaded content a switch picks a look and a wording out of: the libraries a content load filled, and
/// where a style's icon is read from. A host makes one of these per content load and asks it for the load of
/// each switch, so every switch resolves and checks the same way.
/// </summary>
public sealed class PresentationContent
{
    private readonly ThemeLibrary _themes;
    private readonly FontLibrary _fonts;
    private readonly ContentLookup _files;
    private readonly IconSource _icons;

    /// <summary>Takes the libraries a load filled and where an icon's picture comes from.</summary>
    /// <param name="themes">The themes and styles the load declared.</param>
    /// <param name="fonts">The fonts registered, in which a style's font ID is a number.</param>
    /// <param name="files">The load's packs, seen as files, which hold the icons' pictures.</param>
    /// <param name="icons">Where a texture of an icon's ID comes from.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public PresentationContent(
        ThemeLibrary themes,
        FontLibrary fonts,
        ContentLookup files,
        IconSource icons)
    {
        ArgumentNullException.ThrowIfNull(themes);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(icons);

        _themes = themes;
        _fonts = fonts;
        _files = files;
        _icons = icons;
    }

    /// <summary>
    /// The load of a switch to <paramref name="theme"/> and <paramref name="language"/>, for
    /// <see cref="PresentationSwitch.Begin"/>. Nothing is resolved here: the switch runs it off the frame
    /// thread, and a theme this content does not declare is the caller's own mistake, so it throws there
    /// rather than reporting a fault of the packs. The switch checks the language the same way.
    /// </summary>
    /// <param name="theme">The ID of a theme the loaded packs declare.</param>
    /// <param name="language">The code of a language the loaded packs declare.</param>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is null.</exception>
    public PresentationLoad Switching(NamespacedId theme, string language)
    {
        ArgumentNullException.ThrowIfNull(language);

        return faults =>
        {
            var resolved = _themes.Resolve(theme);
            var art = ThemeArt.Of(resolved, _fonts, _files, _icons, faults);
            return new PresentationSet { Theme = resolved, Art = art, Language = language };
        };
    }

    /// <summary>
    /// Registers every font the loaded styles name and that nothing has registered yet, reading each from
    /// the packs by its ID, and answers how many it registered. A host calls this once per content load,
    /// before the first switch: a style's font becomes a number here, and <see cref="ThemeArt"/> reports a
    /// style naming a font nothing registered as a fault. It is what lets a data mod point a style at a font
    /// of its own, since nothing but the styles says which fonts a look needs
    /// (work/m5-themes-text/goal.md, <i>Moddability</i>).
    /// </summary>
    /// <param name="faults">
    /// Where a font no pack holds, or a file too large to be one, is reported with its pack and path. A pack
    /// a player installed is untrusted input, so neither is an exception.
    /// </param>
    /// <returns>How many fonts this call registered, which is zero on a second call over the same load.</returns>
    /// <remarks>
    /// Reading the files is this call's; reading them into faces is <see cref="FontLibrary.Load"/>'s, off the
    /// frame thread. The styles are walked in load order, so the numbers a font gets are the same on every
    /// machine.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="faults"/> is null.</exception>
    public int RegisterTheFontsTheStylesName(ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);

        var registered = 0;
        foreach (var style in _themes.Styles)
        {
            if (style.Font is not { } font || _fonts.TryNumber(font, out _))
            {
                continue;
            }

            var read = _fonts.RegisterFromPacks(_files, font);
            if (read.Error is { } nowhere)
            {
                faults.Add(nowhere);
                continue;
            }

            registered++;
        }

        return registered;
    }
}
