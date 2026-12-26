// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The loading half of the theme library: reading a load's theme and style defs, checking every value a def
/// file wrote as text, and the faults a def that names nothing the engine has leaves behind. Nothing here
/// runs on a frame.
/// </summary>
public sealed partial class ThemeLibrary
{
    /// <summary>
    /// The largest size a style may set, in logical pixels: far past any screen a game runs on, and small
    /// enough that a size always fits the <see langword="int"/> the layout counts pixels in.
    /// </summary>
    internal const int LargestSize = 1 << 16;

    // The fields a fault is about, as a def file writes them: the loader keeps a field's place under the
    // name the file used, so an error points at the value and not only at the def.
    private const string ThemeField = "theme";

    private const string WidgetField = "widget";

    private const string StyleClassField = "styleClass";

    private const string FontField = "font";

    private const string IconField = "icon";

    private const string BasedOnField = "basedOn";

    private const string PaddingField = "padding";

    private const string FontSizeField = "fontSize";

    private const string DelayField = "delay";

    /// <summary>
    /// The longest wait a style may set, in milliseconds: a minute, far past any delay a player would sit
    /// through, and small enough that a time always fits the <see langword="int"/> a frame counts in.
    /// </summary>
    internal const int LongestDelay = 60_000;

    // How a colour is written: a hash and the hexadecimal digits of red, green and blue, with alpha after
    // them when the colour is not opaque. The form every colour picker shows, so a theme reads by eye.
    private const char ColourMark = '#';

    private const int OpaqueColourLength = 7;

    private const int ColourWithAlphaLength = 9;

    private const byte Opaque = 255;

    /// <summary>
    /// Reads the theme and style defs of a load into this library, as a loading stage: a value that is no
    /// colour, no size, no ID and no choice the engine names, a style belonging to a theme no pack declares,
    /// and themes built on each other in a circle are each reported with the pack, file and line of that
    /// value. A load that reported anything publishes nothing, so the themes already in use stay in use.
    /// </summary>
    /// <param name="defs">Every def of the pack set, bound, in load order.</param>
    /// <param name="faults">Where the stage reports what it finds.</param>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);

        var reported = faults.Count;
        var themes = new List<(BoundDef Def, PackTheme Theme)>();
        var styles = new List<(BoundDef Def, PackStyle Style)>();
        foreach (var def in defs.IsDefault ? ImmutableArray<BoundDef>.Empty : defs)
        {
            switch (def.Value)
            {
                case ThemeDef written when TheTheme(def, written, faults) is { } theme:
                    themes.Add((def, theme));
                    break;

                case StyleDef written when TheStyle(def, written, faults) is { } style:
                    styles.Add((def, style));
                    break;

                default:
                    break;
            }
        }

        ReportThemesThatAreNotThere(themes, styles, faults);
        ReportThemesBuiltInACircle(themes, faults);
        if (faults.Count > reported)
        {
            return;
        }

        _loaded = new Loaded(
            [.. themes.Select(static read => read.Theme).OrderBy(static theme => theme.Id)],
            [.. styles.Select(static read => read.Style)]);
    }

    private static PackTheme? TheTheme(BoundDef def, ThemeDef written, ICollection<ContentError> faults)
    {
        var reported = faults.Count;
        var theme = new PackTheme
        {
            Id = def.Id,
            Where = def.Where,
            BasedOn = written.BasedOn is null ? null : TheId(def, BasedOnField, written.BasedOn, faults),
        };

        return faults.Count > reported ? null : theme;
    }

    private static PackStyle? TheStyle(BoundDef def, StyleDef written, ICollection<ContentError> faults)
    {
        var reported = faults.Count;
        var style = new PackStyle
        {
            Id = def.Id,
            Where = def.Where,
            Theme = TheId(def, ThemeField, written.Theme, faults),
            Widget = TheId(def, WidgetField, written.Widget, faults),
            StyleClass = TheStyleClass(def, written.StyleClass, faults),
            Background = TheColour(def, "background", written.Background, faults),
            Backdrop = TheColour(def, "backdrop", written.Backdrop, faults),
            Surface = TheColour(def, "surface", written.Surface, faults),
            Foreground = TheColour(def, "foreground", written.Foreground, faults),
            Accent = TheColour(def, "accent", written.Accent, faults),
            HoveredSurface = TheColour(def, "hoveredSurface", written.HoveredSurface, faults),
            DisabledSurface = TheColour(def, "disabledSurface", written.DisabledSurface, faults),
            DisabledForeground =
                TheColour(def, "disabledForeground", written.DisabledForeground, faults),
            SelectedForeground =
                TheColour(def, "selectedForeground", written.SelectedForeground, faults),
            RefusedSurface = TheColour(def, "refusedSurface", written.RefusedSurface, faults),
            Caret = TheColour(def, "caret", written.Caret, faults),
            Grid = TheColour(def, "grid", written.Grid, faults),
            Composition = TheColour(def, "composition", written.Composition, faults),
            Font = written.Font is null ? null : TheId(def, FontField, written.Font, faults),
            Icon = written.Icon is null ? null : TheId(def, IconField, written.Icon, faults),
            FontSize = TheFontSize(def, written.FontSize, faults),
            Height = ThePixels(def, "height", written.Height, faults),
            Thickness = ThePixels(def, "thickness", written.Thickness, faults),
            Gap = ThePixels(def, "gap", written.Gap, faults),
            WheelStep = ThePixels(def, "wheelStep", written.WheelStep, faults),
            Delay = TheMilliseconds(def, written.Delay, faults),
            Padding = ThePadding(def, written.Padding, faults),
            MainAlignment = TheChoice<MainAlignment>(def, "mainAlignment", written.MainAlignment, faults),
            CrossAlignment = TheChoice<CrossAlignment>(def, "crossAlignment", written.CrossAlignment, faults),
        };

        return faults.Count > reported ? null : style;
    }

    // A style belongs to a theme a theme def of the same load declares, and a theme is built on one: without
    // it the style styles nothing and the theme has nothing under it, and the ID named is almost always a
    // typo for one that is there.
    private static void ReportThemesThatAreNotThere(
        List<(BoundDef Def, PackTheme Theme)> themes,
        List<(BoundDef Def, PackStyle Style)> styles,
        ICollection<ContentError> faults)
    {
        foreach (var (def, style) in styles)
        {
            if (TheThemeNamed(themes, style.Theme) is null)
            {
                faults.Add(NoSuchTheme(def, ThemeField, style.Theme));
            }
        }

        foreach (var (def, theme) in themes)
        {
            if (theme.BasedOn is { } built && TheThemeNamed(themes, built) is null)
            {
                faults.Add(NoSuchTheme(def, BasedOnField, built));
            }
        }
    }

    // Themes built on each other in a circle have no theme at the bottom to take a missing style from, so
    // the circle is reported rather than walked.
    private static void ReportThemesBuiltInACircle(
        List<(BoundDef Def, PackTheme Theme)> themes, ICollection<ContentError> faults)
    {
        foreach (var (def, theme) in themes)
        {
            var walked = theme;
            for (var step = 0; step <= themes.Count; step++)
            {
                if (walked.BasedOn is not { } built || TheThemeNamed(themes, built) is not { } next)
                {
                    break;
                }

                if (next.Id.Equals(theme.Id))
                {
                    faults.Add(new ContentError(
                        ContentErrorKind.ParentCycle,
                        ContentStage.Checks,
                        def.WhereOf(BasedOnField) ?? def.Where,
                        $"Theme '{theme.Id}' is built on itself, around a circle of themes built on each "
                            + "other, so no theme of that circle has one under it to take a style from.")
                    {
                        Ids = [theme.Id.ToString()],
                    });
                    break;
                }

                walked = next;
            }
        }
    }

    private static PackTheme? TheThemeNamed(List<(BoundDef Def, PackTheme Theme)> themes, NamespacedId id)
    {
        foreach (var (_, theme) in themes)
        {
            if (theme.Id.Equals(id))
            {
                return theme;
            }
        }

        return null;
    }

    private static ContentError NoSuchTheme(BoundDef def, string field, NamespacedId named) =>
        new(ContentErrorKind.MissingReference, ContentStage.Checks, def.WhereOf(field) ?? def.Where,
            $"'{named}' is no theme any pack of this load declares.")
        {
            Ids = [def.Id.ToString(), named.ToString()],
        };
}
