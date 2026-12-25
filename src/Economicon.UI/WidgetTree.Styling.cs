// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

// The look a screen is drawn in: the theme the tree carries and the style number each of its widgets reads
// by. Resolving happens here, when a widget is added and when the theme changes; a frame only reads.
public sealed partial class WidgetTree
{
    /// <summary>
    /// The slot a theme styles the focus mark by: not a widget kind at all, because the mark belongs to the
    /// screen and not to the widget it runs round, but a slot a style def names in the same <c>widget</c>
    /// field, so a theme sets the mark's colour and its thickness exactly as it styles a button.
    /// </summary>
    public static NamespacedId FocusMark => new("engine:focus-mark");

    private ResolvedTheme _theme = ResolvedTheme.Nothing;

    // The style the focus mark is drawn from, looked up once per theme change as a widget's is: the mark is
    // written every frame a widget holds the keyboard, and that frame reads an array.
    private int _focusMarkStyle = ResolvedTheme.NothingStyled;

    /// <summary>
    /// The theme this screen is drawn in, which is <see cref="ResolvedTheme.Nothing"/> until a host gives it
    /// one: then every widget draws in its own defaults.
    /// </summary>
    public ResolvedTheme Theme => _theme;

    /// <summary>
    /// The face every widget of this screen lays its text out in, or null while each keeps the one it was made
    /// with. A frame draws a whole screen in one font, so a widget kind of a mod's own that draws text lays it
    /// out in this face where there is one, or it names the glyphs of a font the frame is not drawn in.
    /// </summary>
    public IFontFace? Face { get; private set; }

    /// <summary>
    /// Draws this screen in another theme, with every widget's text in the face it was made with. That is
    /// right only while the frame draws those faces' own font: a theme that brings a font goes in with its
    /// face, through <see cref="Restyle(ResolvedTheme, IFontFace)"/>.
    /// </summary>
    /// <param name="theme">The theme a host resolved, or <see cref="ResolvedTheme.Nothing"/> for none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
    public void Restyle(ResolvedTheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        TakeTheLook(theme, face: null);
    }

    /// <summary>
    /// Draws this screen in another theme and another font: every widget's style is resolved again from its
    /// kind and style class, and the whole screen is laid out again in <paramref name="face"/>, because a
    /// theme sets a font, sizes and spacing as well as colours. A host calls this when a
    /// <see cref="PresentationSwitch"/> settles, never per frame.
    /// </summary>
    /// <param name="theme">The theme a host resolved, or <see cref="ResolvedTheme.Nothing"/> for none.</param>
    /// <param name="face">
    /// The face of the font the frames draw this screen in from now on, which is the one whose number goes to
    /// <see cref="UiDrawer.Draw"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="theme"/> or <paramref name="face"/> is null.
    /// </exception>
    public void Restyle(ResolvedTheme theme, IFontFace face)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(face);
        TakeTheLook(theme, face);
    }

    private void TakeTheLook(ResolvedTheme theme, IFontFace? face)
    {
        Face = face;
        _theme = theme;
        _focusMarkStyle = theme.StyleOf(FocusMark, null);
        for (var widget = 0; widget < Count; widget++)
        {
            _widgets[widget].Style = StyleFor(_widgets[widget].Kind, _widgets[widget].StyleClass);
            _widgets[widget].Layout = LaidOutUnderItsStyle(widget);
        }

        for (var drawn = 0; drawn < _drawnCount; drawn++)
        {
            TellTheKindItWasRestyled(_drawn[drawn]);
        }

        MakeEverythingStale();
    }

    /// <summary>
    /// What this widget is drawn with under the theme in use: an array read, safe to do per frame. A field
    /// the theme sets nothing for reads as nothing, which is the widget's own default to fill in.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="widget"/> is no widget of this tree.</exception>
    public ref readonly ResolvedStyle StyleOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return ref _theme.Style(_widgets[widget].Style);
    }

    /// <summary>
    /// The number of the style the widget is drawn from, which is what
    /// <see cref="ThemeArt.FontOf"/> and <see cref="ThemeArt.IconOf"/> are read by.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="widget"/> is no widget of this tree.</exception>
    public int StyleNumberOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _widgets[widget].Style;
    }

    /// <summary>The style class the screen gave this widget, or nothing for the plain style of its kind.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="widget"/> is no widget of this tree.</exception>
    public string? StyleClassOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _widgets[widget].StyleClass;
    }

    /// <summary>
    /// The number of the style of one class of a widget's own kind, for a kind whose parts are styled apart
    /// from the whole, as a table's header is. Asked when the widget is added or the theme changes, never
    /// per frame: it looks a style up by text.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="widget"/> is no widget of this tree.</exception>
    public int StyleNumberOf(int widget, string? styleClass)
    {
        ThrowIfNotAWidget(widget);
        return StyleFor(_widgets[widget].Kind, styleClass);
    }

    // A container has no kind of its own to read a style, so the spacing and the two choices of its style
    // reach it through the layout, filling in what the screen asked nothing for: a gap of zero, a padding of
    // nothing and an alignment left at its default all mean "whatever the look says" (WidgetLayout). Every
    // other kind reads its own style itself, so a style's spacing is never taken off a widget twice.
    private WidgetLayout LaidOutUnderItsStyle(int widget)
    {
        var asked = _widgets[widget].Asked;
        var kind = _widgets[widget].Kind;
        if (kind != RowKind && kind != ColumnKind && kind != ScrollKind)
        {
            return asked;
        }

        ref readonly var style = ref _theme.Style(_widgets[widget].Style);
        return asked with
        {
            Gap = asked.Gap != 0 ? asked.Gap : style.Gap ?? 0,
            Padding = asked.Padding != default ? asked.Padding : style.Padding ?? default,
            MainAlignment = asked.MainAlignment != default
                ? asked.MainAlignment
                : style.MainAlignment ?? default,
            CrossAlignment = asked.CrossAlignment != default
                ? asked.CrossAlignment
                : style.CrossAlignment ?? default,
        };
    }

    private int StyleFor(int kind, string? styleClass) =>
        _theme.StyleOf(_types.IdOfKind(kind), styleClass);

    // A kind reads its own state to keep the style numbers of its parts, so a widget added holding nothing is
    // not told: reading its state throws, and the screen that added it is already wrong.
    private void TellTheKindItWasRestyled(int widget)
    {
        if (_states[widget] is not null)
        {
            _types.TypeOf(_widgets[widget].Kind)!.Restyled(this, widget);
        }
    }
}
