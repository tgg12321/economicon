// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// Flattening the loaded styles into one theme a frame can read: the styles of the theme a host picked and
/// of every theme it is built on, laid over each other field by field into dense arrays. This runs when the
/// theme changes, never on a frame.
/// </summary>
public sealed partial class ThemeLibrary
{
    /// <summary>
    /// Resolves <paramref name="theme"/> into the style of every widget kind and style class it styles.
    /// A theme is built over the whole theme under it, its style classes included, and within one theme a
    /// style class is laid over the widget kind's own style field by field; two styles of one slot settle in
    /// load order, the later winning.
    /// </summary>
    /// <param name="theme">The ID of a theme a loaded pack declared.</param>
    /// <returns>The resolved theme, which a widget reads its style out of by number.</returns>
    /// <exception cref="ArgumentException">No loaded pack declares a theme of that ID.</exception>
    public ResolvedTheme Resolve(NamespacedId theme)
    {
        // One read of the published set, so a load running off the frame thread cannot swap it halfway
        // through a resolve.
        var loaded = _loaded;
        var chain = ChainOf(loaded.Themes, theme);
        var slots = SlotsOf(loaded.Styles, chain);

        var styles = new ResolvedStyle[slots.Length + 1];
        var widgets = new NamespacedId[styles.Length];
        var classes = new string?[styles.Length];
        var sources = new PackStyle?[styles.Length * ResolvedTheme.FieldCount];
        for (var slot = 0; slot < slots.Length; slot++)
        {
            var at = slot + 1;
            widgets[at] = slots[slot].Widget;
            classes[at] = slots[slot].Class;
            var from = sources.AsSpan(at * ResolvedTheme.FieldCount, ResolvedTheme.FieldCount);
            RecordTheSlot(loaded.Styles, chain, slots[slot], from);
            styles[at] = StyleFrom(from);
        }

        return new ResolvedTheme(theme, styles, widgets, classes, sources);
    }

    // The themes to lay over each other, the one at the bottom first: the theme a host picked, then the
    // theme it is built on, and so on. The load has reported a circle of themes built on each other
    // (ReportThemesBuiltInACircle), so a published set has none and this walk ends.
    private static ImmutableArray<NamespacedId> ChainOf(
        ImmutableArray<PackTheme> themes, NamespacedId theme)
    {
        var walked = Named(themes, theme);
        if (walked is null)
        {
            throw new ArgumentException(
                $"'{theme}' is no theme a loaded pack declares. The themes there are: "
                    + $"{string.Join(", ", themes.Select(static each => each.Id))}.",
                nameof(theme));
        }

        var chain = new List<NamespacedId>();
        while (walked is not null)
        {
            chain.Add(walked.Id);
            walked = walked.BasedOn is { } under ? Named(themes, under) : null;
        }

        chain.Reverse();
        return [.. chain];
    }

    private static PackTheme? Named(ImmutableArray<PackTheme> themes, NamespacedId id)
    {
        foreach (var theme in themes)
        {
            if (theme.Id.Equals(id))
            {
                return theme;
            }
        }

        return null;
    }

    // Every widget kind and style class the chain's styles name, each one slot. A widget kind always gets
    // its plain slot, so asking for the kind alone, or for a class no style of it names, has an answer.
    private static ImmutableArray<(NamespacedId Widget, string? Class)> SlotsOf(
        ImmutableArray<PackStyle> styles, ImmutableArray<NamespacedId> chain)
    {
        var slots = new List<(NamespacedId Widget, string? Class)>();
        foreach (var style in styles)
        {
            if (!chain.Contains(style.Theme))
            {
                continue;
            }

            Note(slots, (style.Widget, null));
            if (style.StyleClass is not null)
            {
                Note(slots, (style.Widget, style.StyleClass));
            }
        }

        slots.Sort(ByWidgetThenClass);
        return [.. slots];
    }

    private static void Note(
        List<(NamespacedId Widget, string? Class)> slots, (NamespacedId Widget, string? Class) slot)
    {
        if (!slots.Contains(slot))
        {
            slots.Add(slot);
        }
    }

    // Sorted, so the style numbers of a theme depend on what the packs wrote and not on the order a list
    // happened to grow in; the plain style of a kind comes before its classes.
    private static int ByWidgetThenClass(
        (NamespacedId Widget, string? Class) left, (NamespacedId Widget, string? Class) right)
    {
        var widget = left.Widget.CompareTo(right.Widget);
        return widget != 0 ? widget : string.CompareOrdinal(left.Class, right.Class);
    }

    private static void RecordTheSlot(
        ImmutableArray<PackStyle> styles,
        ImmutableArray<NamespacedId> chain,
        (NamespacedId Widget, string? Class) slot,
        Span<PackStyle?> from)
    {
        foreach (var level in chain)
        {
            RecordTheLevel(styles, level, slot.Widget, null, from);
            if (slot.Class is not null)
            {
                RecordTheLevel(styles, level, slot.Widget, slot.Class, from);
            }
        }
    }

    // Every style of one theme that styles this widget kind at this level, in load order, so the later of
    // two styles of one slot is the one left standing.
    private static void RecordTheLevel(
        ImmutableArray<PackStyle> styles,
        NamespacedId theme,
        NamespacedId widget,
        string? styleClass,
        Span<PackStyle?> from)
    {
        foreach (var style in styles)
        {
            if (style.Theme.Equals(theme)
                && style.Widget.Equals(widget)
                && string.Equals(style.StyleClass, styleClass, StringComparison.Ordinal))
            {
                Record(style, from);
            }
        }
    }

    // Only where a value comes from is recorded, and the resolved value is read back out of that style
    // below, so a resolved field and the source it names can never disagree.
    private static void Record(PackStyle style, Span<PackStyle?> from)
    {
        Set(style.Background, style, from, StyleField.Background);
        Set(style.Backdrop, style, from, StyleField.Backdrop);
        Set(style.Surface, style, from, StyleField.Surface);
        Set(style.Foreground, style, from, StyleField.Foreground);
        Set(style.Accent, style, from, StyleField.Accent);
        Set(style.HoveredSurface, style, from, StyleField.HoveredSurface);
        Set(style.DisabledSurface, style, from, StyleField.DisabledSurface);
        Set(style.DisabledForeground, style, from, StyleField.DisabledForeground);
        Set(style.SelectedForeground, style, from, StyleField.SelectedForeground);
        Set(style.RefusedSurface, style, from, StyleField.RefusedSurface);
        Set(style.Caret, style, from, StyleField.Caret);
        Set(style.Grid, style, from, StyleField.Grid);
        Set(style.Composition, style, from, StyleField.Composition);
        Set(style.Font, style, from, StyleField.Font);
        Set(style.Icon, style, from, StyleField.Icon);
        Set(style.FontSize, style, from, StyleField.FontSize);
        Set(style.Height, style, from, StyleField.Height);
        Set(style.Thickness, style, from, StyleField.Thickness);
        Set(style.Gap, style, from, StyleField.Gap);
        Set(style.WheelStep, style, from, StyleField.WheelStep);
        Set(style.Delay, style, from, StyleField.Delay);
        Set(style.Padding, style, from, StyleField.Padding);
        Set(style.MainAlignment, style, from, StyleField.MainAlignment);
        Set(style.CrossAlignment, style, from, StyleField.CrossAlignment);
    }

    private static void Set<TValue>(
        TValue? value, PackStyle style, Span<PackStyle?> from, StyleField field)
        where TValue : struct
    {
        if (value is not null)
        {
            from[(int)field] = style;
        }
    }

    private static ResolvedStyle StyleFrom(ReadOnlySpan<PackStyle?> from) => ColoursFrom(from) with
    {
        Font = from[(int)StyleField.Font]?.Font,
        Icon = from[(int)StyleField.Icon]?.Icon,
        FontSize = from[(int)StyleField.FontSize]?.FontSize,
        Height = from[(int)StyleField.Height]?.Height,
        Thickness = from[(int)StyleField.Thickness]?.Thickness,
        Gap = from[(int)StyleField.Gap]?.Gap,
        WheelStep = from[(int)StyleField.WheelStep]?.WheelStep,
        Delay = from[(int)StyleField.Delay]?.Delay,
        Padding = from[(int)StyleField.Padding]?.Padding,
        MainAlignment = from[(int)StyleField.MainAlignment]?.MainAlignment,
        CrossAlignment = from[(int)StyleField.CrossAlignment]?.CrossAlignment,
    };

    private static ResolvedStyle ColoursFrom(ReadOnlySpan<PackStyle?> from) => new()
    {
        Background = from[(int)StyleField.Background]?.Background,
        Backdrop = from[(int)StyleField.Backdrop]?.Backdrop,
        Surface = from[(int)StyleField.Surface]?.Surface,
        Foreground = from[(int)StyleField.Foreground]?.Foreground,
        Accent = from[(int)StyleField.Accent]?.Accent,
        HoveredSurface = from[(int)StyleField.HoveredSurface]?.HoveredSurface,
        DisabledSurface = from[(int)StyleField.DisabledSurface]?.DisabledSurface,
        DisabledForeground = from[(int)StyleField.DisabledForeground]?.DisabledForeground,
        SelectedForeground = from[(int)StyleField.SelectedForeground]?.SelectedForeground,
        RefusedSurface = from[(int)StyleField.RefusedSurface]?.RefusedSurface,
        Caret = from[(int)StyleField.Caret]?.Caret,
        Grid = from[(int)StyleField.Grid]?.Grid,
        Composition = from[(int)StyleField.Composition]?.Composition,
    };
}
