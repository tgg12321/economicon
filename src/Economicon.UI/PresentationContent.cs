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
    private readonly TextLibrary _texts;
    private readonly FontLibrary _fonts;
    private readonly ContentLookup _files;
    private readonly IconSource _icons;

    /// <summary>Takes the libraries a load filled and where an icon's picture comes from.</summary>
    /// <param name="themes">The themes and styles the load declared.</param>
    /// <param name="texts">The wordings and languages the load declared.</param>
    /// <param name="fonts">The fonts registered, in which a style's font ID is a number.</param>
    /// <param name="files">The load's packs, seen as files, which hold the icons' pictures.</param>
    /// <param name="icons">Where a texture of an icon's ID comes from.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public PresentationContent(
        ThemeLibrary themes,
        TextLibrary texts,
        FontLibrary fonts,
        ContentLookup files,
        IconSource icons)
    {
        ArgumentNullException.ThrowIfNull(themes);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(icons);

        _themes = themes;
        _texts = texts;
        _fonts = fonts;
        _files = files;
        _icons = icons;
    }

    /// <summary>
    /// The load of a switch to <paramref name="theme"/> and <paramref name="language"/>, for
    /// <see cref="PresentationSwitch.Begin"/>. Nothing is resolved here: the switch runs it off the frame
    /// thread, and a theme or a language this content does not declare is the caller's own mistake, so it
    /// throws there rather than reporting a fault of the packs.
    /// </summary>
    /// <param name="theme">The ID of a theme the loaded packs declare.</param>
    /// <param name="language">The code of a language the loaded packs declare.</param>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is null.</exception>
    public PresentationLoad Switching(NamespacedId theme, string language)
    {
        ArgumentNullException.ThrowIfNull(language);

        return faults =>
        {
            RefuseALanguageNoPackDeclares(language);
            var resolved = _themes.Resolve(theme);
            var art = ThemeArt.Of(resolved, _fonts, _files, _icons, faults);
            return new PresentationSet { Theme = resolved, Art = art, Language = language };
        };
    }

    private void RefuseALanguageNoPackDeclares(string language)
    {
        foreach (var declared in _texts.Languages)
        {
            if (string.Equals(declared.Code, language, StringComparison.Ordinal))
            {
                return;
            }
        }

        throw new ArgumentException(
            $"'{language}' is no language any loaded pack declares.", nameof(language));
    }
}
