// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Mods;
using Economicon.Sim;
using Economicon.UI;

namespace SampleScreen.Run;

/// <summary>
/// The code the run's packs carry, as the program that composes the host sees it: the modules the simulation
/// ticks and the screens a pack brought of its own. The sample's own packs carry none, so a run that was
/// given no mod folder holds nothing here and every call below reads one length and leaves.
/// </summary>
/// <remarks>
/// The loader's own types stop here. A game's interface code never names them (design section 3), so what
/// reaches the view is a lookup of bindings by screen and not a list of packs.
/// </remarks>
internal sealed class PacksOwnCode
{
    private readonly ImmutableArray<IPackScreens> _screens;

    private PacksOwnCode(
        ImmutableArray<IModule> modules, ImmutableArray<IPackScreens> screens, TextLibrary texts)
    {
        Modules = modules;
        _screens = screens;
        Texts = texts;
    }

    /// <summary>The modules the packs brought, which the world is built with beside the sample's own.</summary>
    public ImmutableArray<IModule> Modules { get; }

    /// <summary>
    /// The wordings a pack's own screens are handed to read their labels out of. Empty: the sample screen's
    /// own pack declares no language, so no screen of this load reads a wording and every screen over it
    /// words itself in its layout file. A pack whose screens read one is refused by the load, which names
    /// the def type nothing here registers.
    /// </summary>
    public TextLibrary Texts { get; }

    /// <summary>
    /// Loads the code <paramref name="packs"/> carry and makes its modules and its screens, or fails naming
    /// the pack and the file: a pack that carries code a run cannot load is not a run that draws it anyway.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// An assembly could not be loaded, a declaration could not be read, or a module or screens object could
    /// not be made.
    /// </exception>
    public static PacksOwnCode Of(PackSet packs, TextLibrary texts)
    {
        // draws: true, because this program draws: a pack's presentation assembly is loaded here, where a
        // headless run of the same packs leaves it closed (LoadedCode.Of).
        var code = LoadedCode.Of(packs, draws: true);
        RefuseWhatWentWrong(code.Errors, "the code its packs carry could not be loaded");

        // One instance of each module, which registers the def types, the rule values and the world's own
        // stores and systems: nothing of a mod is made twice.
        var modules = PackModules.Of(code);
        RefuseWhatWentWrong(modules.Errors, "the modules its packs bring could not be read");
        var screens = PackScreens.Of(code);
        RefuseWhatWentWrong(screens.Errors, "the screens its packs bring could not be read");

        return new PacksOwnCode(
            [.. modules.Modules.Select(module => module.New())], screens.Screens, texts);
    }

    /// <summary>
    /// Takes every view model the packs registered into <paramref name="views"/>, before the content load
    /// that reads the layout files naming them.
    /// </summary>
    public void Register(ViewModelTypes views)
    {
        foreach (var brought in _screens)
        {
            brought.Register(views);
        }
    }

    /// <summary>
    /// Subscribes every pack's screens to the publications of <paramref name="world"/> they read, from the
    /// thread that owns it: the subscription has to be in place before the world's first publish.
    /// </summary>
    public void Subscribe(World world)
    {
        foreach (var brought in _screens)
        {
            brought.Subscribe(world);
        }
    }

    /// <summary>
    /// Takes the newest publication each pack's screens were handed, which a frame does before it draws.
    /// Allocates nothing: it is on the frame path.
    /// </summary>
    public void TakeTheNewest()
    {
        foreach (var brought in _screens)
        {
            brought.TakeTheNewest();
        }
    }

    /// <summary>
    /// The bindings a pack handed over for <paramref name="screen"/>, or null for a screen no pack brought:
    /// the view model a screen names is read off the load rather than guessed from the screen's ID, so a
    /// pack that adds a widget to the sample's own screen leaves that screen the sample's to bind. New
    /// bindings for every opening, because the widgets of a screen that has been closed are gone.
    /// </summary>
    public ScreenBindings? BindingsFor(ScreenLibrary screens, NamespacedId screen)
    {
        ArgumentNullException.ThrowIfNull(screens);
        if (TheViewNamedBy(screens, screen) is not { } view)
        {
            return null;
        }

        foreach (var brought in _screens)
        {
            var bindings = brought.Bindings(this.Texts);
            if (bindings.View == view)
            {
                return bindings;
            }
        }

        return null;
    }

    private static NamespacedId? TheViewNamedBy(ScreenLibrary screens, NamespacedId screen)
    {
        foreach (var published in screens.Screens)
        {
            if (published.Id == screen)
            {
                return published.View;
            }
        }

        return null;
    }

    private static void RefuseWhatWentWrong(ImmutableArray<ContentError> errors, string what)
    {
        if (!errors.IsEmpty)
        {
            throw new InvalidOperationException(
                $"The sample screen cannot run: {what}: "
                + string.Join("; ", errors.Select(error => error.Message)));
        }
    }
}
