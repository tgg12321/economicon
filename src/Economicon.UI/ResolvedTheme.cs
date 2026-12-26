// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// One theme, resolved: every widget kind and style class the theme styles, flattened into dense arrays
/// once, so a frame asks for a style by its number and reads it out of an array rather than looking one up
/// by text. A widget asks <see cref="StyleOf"/> once, when the theme changes, and keeps the number.
/// </summary>
public sealed class ResolvedTheme
{
    /// <summary>
    /// The style a widget gets that no style of this theme names: every field nothing, so the widget falls
    /// back on its own defaults. Always a style of every resolved theme, so a widget always has a number to
    /// read by.
    /// </summary>
    public const int NothingStyled = 0;

    // How many fields a style has, taken from the last of them. A field added to the enum must be added
    // here too, which ResolvedThemeTests holds this to: nothing in the compiler catches a field appended
    // after this one, and the arrays below would then be one short of the enum.
    internal const int FieldCount = (int)StyleField.SelectedForeground + 1;

    // The ID of the theme that styles nothing, which is no theme a pack can declare: a pack's themes are
    // named by the pack they came from, and no pack is called engine.
    private static NamespacedId NoTheme => new("engine:no-theme");

    private readonly ResolvedStyle[] _styles;
    private readonly NamespacedId[] _widgets;
    private readonly string?[] _classes;

    // One per style and field, in StyleField order: the style def whose value the resolved field holds, or
    // nothing where no style of the theme set that field.
    private readonly PackStyle?[] _sources;

    internal ResolvedTheme(
        NamespacedId theme,
        ResolvedStyle[] styles,
        NamespacedId[] widgets,
        string?[] classes,
        PackStyle?[] sources)
    {
        Theme = theme;
        _styles = styles;
        _widgets = widgets;
        _classes = classes;
        _sources = sources;
        NamesABackdrop = AnyStyleNamesABackdrop(styles);
    }

    /// <summary>
    /// The theme of a screen no host has given one: it styles nothing at all, so every widget reads
    /// <see cref="NothingStyled"/> and draws in its own defaults. A screen drawn before any theme is
    /// resolved, and a test that is not about themes, carry this one.
    /// </summary>
    public static ResolvedTheme Nothing =>
        new(NoTheme, [default], [default], [null], new PackStyle?[FieldCount]);

    /// <summary>The theme this was resolved from, which is the ID a host picked.</summary>
    public NamespacedId Theme { get; }

    /// <summary>
    /// How many styles the theme resolved to: one per widget kind and style class it styles, and
    /// <see cref="NothingStyled"/>.
    /// </summary>
    public int Count => _styles.Length;

    /// <summary>
    /// Whether any style of this theme names a <see cref="ResolvedStyle.Backdrop"/>. Answered once, while
    /// the theme is resolved, so the drawing descent asks it once a frame instead of reading the style of
    /// every container to find out that none paints anything: a theme that names no backdrop costs a screen
    /// of containers nothing (work/panel-look/progress.md, T5).
    /// </summary>
    internal bool NamesABackdrop { get; }

    /// <summary>
    /// The number the style of this widget kind and style class is read by. A class no style of the kind
    /// names falls back to the kind's own style, and a kind nothing styles to <see cref="NothingStyled"/>.
    /// Asked once per theme change, never per frame.
    /// </summary>
    /// <param name="widget">The ID the widget kind is registered under.</param>
    /// <param name="styleClass">The class the widget carries, or nothing for the kind's plain style.</param>
    public int StyleOf(NamespacedId widget, string? styleClass)
    {
        var plain = NothingStyled;
        for (var style = 1; style < _widgets.Length; style++)
        {
            if (!_widgets[style].Equals(widget))
            {
                continue;
            }

            if (string.Equals(_classes[style], styleClass, StringComparison.Ordinal))
            {
                return style;
            }

            if (_classes[style] is null)
            {
                plain = style;
            }
        }

        return plain;
    }

    /// <summary>What the widget of that style number is drawn with: an array read, safe to do per frame.</summary>
    /// <param name="style">A number <see cref="StyleOf"/> answered.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="style"/> is no style of this theme.
    /// </exception>
    public ref readonly ResolvedStyle Style(int style)
    {
        ThrowIfNotAStyle(style);
        return ref _styles[style];
    }

    /// <summary>The widget kind a style number styles, empty for <see cref="NothingStyled"/>.</summary>
    /// <param name="style">A number <see cref="StyleOf"/> answered.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="style"/> is no style of this theme.
    /// </exception>
    public NamespacedId WidgetOf(int style)
    {
        ThrowIfNotAStyle(style);
        return _widgets[style];
    }

    /// <summary>
    /// The style class a style number styles, or nothing where it is the plain style of its widget kind.
    /// </summary>
    /// <param name="style">A number <see cref="StyleOf"/> answered.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="style"/> is no style of this theme.
    /// </exception>
    public string? StyleClassOf(int style)
    {
        ThrowIfNotAStyle(style);
        return _classes[style];
    }

    /// <summary>
    /// The style def a resolved field came from, with the pack, file and line it was written on, or nothing
    /// where no style of the theme set that field.
    /// </summary>
    /// <param name="style">A number <see cref="StyleOf"/> answered.</param>
    /// <param name="field">The field of that style to trace.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="style"/> is no style of this theme, or <paramref name="field"/> is no style field.
    /// </exception>
    public PackStyle? SourceOf(int style, StyleField field)
    {
        ThrowIfNotAStyle(style);
        ArgumentOutOfRangeException.ThrowIfNegative((int)field, nameof(field));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)field, FieldCount, nameof(field));
        return _sources[(style * FieldCount) + (int)field];
    }

    private static bool AnyStyleNamesABackdrop(ResolvedStyle[] styles)
    {
        foreach (ref readonly var style in styles.AsSpan())
        {
            if (style.Backdrop is not null)
            {
                return true;
            }
        }

        return false;
    }

    private void ThrowIfNotAStyle(int style)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(style);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(style, _styles.Length);
    }
}
