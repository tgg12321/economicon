// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.DrivenHost;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The engine's own tools pack, loaded the way a game loads it: the folder it travels in opened through
/// <see cref="PackSet.Open"/>, the presentation def types registered as a module registers them, and the
/// theme and screen libraries' own stages attached to the load. Nothing here reaches past the public loading
/// path, so what these tests load is what a game's load order gets.
/// </summary>
internal sealed class LoadedTools
{
    /// <summary>The size the tools' text is measured at, which no test depends on.</summary>
    internal const int PixelSize = 13;

    private LoadedTools(ContentLoad load, ScreenLibrary screens, ThemeLibrary themes, InputBindings bindings)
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
    /// The bindings the pack's own key file was read into, which is the only place the key the tools open on
    /// is written down.
    /// </summary>
    internal InputBindings Bindings { get; }

    /// <summary>The font the tools are measured in: metrics only, because no test here draws a glyph.</summary>
    internal static IFontFace Face { get; } = new FixedAdvanceFace();

    /// <summary>
    /// Loads the pack as it is committed, with the tools' view model registered before the load.
    /// <paramref name="alsoThese"/> are further pack folders loaded beside it, in the order given, which is
    /// how a mod that patches one of the tools' defs reaches the same load.
    /// </summary>
    internal static LoadedTools Read(params string[] alsoThese) => Into(new InputBindings(), alsoThese);

    /// <summary>
    /// The same load with <paramref name="widgets"/> as its widget kinds rather than the engine's alone and
    /// <paramref name="itsDefTypes"/> registering def types beside the tools' own, which is how a mod whose
    /// panel is built of a kind of its own reaches the tools' screen: a game hands in both exactly this way.
    /// </summary>
    internal static LoadedTools ReadWith(
        WidgetTypes widgets, IModule itsDefTypes, params string[] alsoThese) =>
        Into(new InputBindings(), widgets, itsDefTypes, alsoThese);

    /// <summary>
    /// The same load, read into <paramref name="bindings"/> rather than into bindings of its own, which is
    /// how a host's own bindings come to hold the key the tools open on.
    /// </summary>
    internal static LoadedTools Into(InputBindings bindings, params string[] alsoThese) =>
        Into(bindings, new WidgetTypes(), itsDefTypes: null, alsoThese);

    private static LoadedTools Into(
        InputBindings bindings, WidgetTypes widgets, IModule? itsDefTypes, string[] alsoThese)
    {
        var views = new ViewModelTypes();
        ToolsScreen.RegisterTheViewModel(views);
        var screens = new ScreenLibrary(widgets, views);
        var themes = new ThemeLibrary();
        using var packs = PackSet.Open([ToolsScreen.PackFolder, .. alsoThese]);
        var load = ContentLoad.Of(
            packs,
            itsDefTypes is null
                ? ModuleDefTypes.Of(new ToolsDefsModule())
                : ModuleDefTypes.Of(new ToolsDefsModule(), itsDefTypes),
            new RuleValueCatalogue([]),
            themes.Load,
            screens.Load,
            bindings.Load);
        return new LoadedTools(load, screens, themes, bindings);
    }

    /// <summary>
    /// Reads the same packs into these same libraries again, with <paramref name="alsoThese"/> beside the
    /// tools' own pack, which is what a reload of a running game's packs does: the libraries publish the
    /// layout and the theme as they stand on disk now, and whatever was built from the last read is still on
    /// screen until something builds it again.
    /// </summary>
    internal ContentLoad ReadAgain(params string[] alsoThese)
    {
        using var packs = PackSet.Open([ToolsScreen.PackFolder, .. alsoThese]);
        return ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new ToolsDefsModule()),
            new RuleValueCatalogue([]),
            this.Themes.Load,
            this.Screens.Load);
    }

    /// <summary>The faults of the load as one line, for a failing assertion to name them.</summary>
    internal string Faults() => string.Join("; ", this.Load.Errors.Select(fault => fault.Message));
}
