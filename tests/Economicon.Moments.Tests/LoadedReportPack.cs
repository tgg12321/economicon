// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.DrivenHost;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Moments.Tests;

/// <summary>
/// The engine's own report pack, loaded the way a game loads it: the folder it travels in opened through
/// <see cref="PackSet.Open"/>, the presentation def types registered as a module registers them, and the
/// theme and screen libraries' own stages attached to the load. Nothing here reaches past the public loading
/// path, so what these tests load is what a game's load order gets.
/// </summary>
internal sealed class LoadedReportPack
{
    /// <summary>The size the note box's text is measured at, which no test depends on.</summary>
    internal const int PixelSize = 13;

    private LoadedReportPack(
        ContentLoad load, ScreenLibrary screens, ThemeLibrary themes, InputBindings bindings)
    {
        this.Load = load;
        this.Screens = screens;
        this.Themes = themes;
        this.Bindings = bindings;
    }

    /// <summary>What the load made of the pack, which every test asserts is faultless before it goes on.</summary>
    internal ContentLoad Load { get; }

    internal ScreenLibrary Screens { get; }

    internal ThemeLibrary Themes { get; }

    /// <summary>
    /// The bindings the pack's own key file was read into, which is the only place the key a report is
    /// collected on is written down.
    /// </summary>
    internal InputBindings Bindings { get; }

    /// <summary>The font the box is measured in: metrics only, because no test here draws a glyph.</summary>
    internal static IFontFace Face { get; } = new FixedAdvanceFace();

    /// <summary>
    /// Loads the pack as it is committed, with the note box's view model registered before the load.
    /// <paramref name="alsoThese"/> are further pack folders loaded beside it, in the order given, which is
    /// how a mod that patches one of its defs reaches the same load.
    /// </summary>
    internal static LoadedReportPack Read(params string[] alsoThese) =>
        Into(new InputBindings(), alsoThese);

    /// <summary>
    /// The same load, read into <paramref name="bindings"/> rather than into bindings of its own, which is
    /// how a host's own bindings come to hold the key a report is collected on.
    /// </summary>
    internal static LoadedReportPack Into(InputBindings bindings, params string[] alsoThese)
    {
        var views = new ViewModelTypes();
        NoteBox.RegisterTheViewModel(views);
        var screens = new ScreenLibrary(new WidgetTypes(), views);
        var themes = new ThemeLibrary();
        using var packs = PackSet.Open([MomentReporting.PackFolder, .. alsoThese]);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new ReportDefsModule()),
            new RuleValueCatalogue([]),
            themes.Load,
            screens.Load,
            bindings.Load);
        return new LoadedReportPack(load, screens, themes, bindings);
    }

    /// <summary>
    /// A note box built over this load, closed until it is asked for a note, measured in
    /// <paramref name="face"/> at <paramref name="pixelSize"/> pixels or in the metrics-only face where no
    /// test here draws a glyph.
    /// </summary>
    internal NoteBox Box(TimeProvider? clock = null, IFontFace? face = null, int pixelSize = PixelSize) =>
        new(this.Screens, this.Themes, clock ?? TimeProvider.System, face ?? Face, pixelSize);

    /// <summary>The faults of the load as one line, for a failing assertion to name them.</summary>
    internal string Faults() => string.Join("; ", this.Load.Errors.Select(fault => fault.Message));
}
