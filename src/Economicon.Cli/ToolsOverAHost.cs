// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.DevTools;
using Economicon.Host;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The engine's development tools composed over a host the way a game's own program composes them, which is
/// what the scenes that measure the tools are built on
/// (<c>SampleScene.Run.DevelopmentToolsOverTheScene</c>): the tools' pack read through the ordinary content
/// path, the engine's presentation def types registered as a host registers them, the theme and screen
/// libraries' own stages attached to the load, and the key their pack binds read into the host's own
/// bindings.
/// </summary>
internal static class ToolsOverAHost
{
    /// <summary>
    /// The tools over <paramref name="host"/>, closed until their key is pressed. <paramref name="run"/> is
    /// what a line typed into their console is run by and <paramref name="change"/> what a tunable change is
    /// submitted through, which is what a game hands in; the state queries they inspect, plot and profile
    /// through are the host's own.
    /// </summary>
    /// <exception cref="InvalidOperationException">The tools' pack beside the binary did not load.</exception>
    /// <param name="host">The host the tools are composed over.</param>
    /// <param name="run">What a line typed into their console is run by.</param>
    /// <param name="change">What a tunable change is submitted through.</param>
    /// <param name="time">
    /// The time controls the panel drives the run with, for a scene that drives them itself as well, or null
    /// for controls of the tools' own.
    /// </param>
    /// <param name="scrubbing">
    /// The playback the scrubber panel moves, for a scene whose host is playing a recording back, or null
    /// where the scene scrubs nothing and the panel says so.
    /// </param>
    internal static ToolsScreen Opened(
        GameHost host,
        ConsoleRun run,
        TunableChange change,
        TimeControls? time = null,
        ReplayScrubbing? scrubbing = null)
    {
        var views = new ViewModelTypes();
        ToolsScreen.RegisterTheViewModel(views);
        var screens = new ScreenLibrary(new WidgetTypes(), views);
        var themes = new ThemeLibrary();
        using var packs = PackSet.Open([ToolsScreen.PackFolder]);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new PresentationDefsModule()),
            new RuleValueCatalogue([]),
            themes.Load,
            screens.Load,
            host.Bindings.Load);
        if (load.Errors.Length > 0)
        {
            throw new InvalidOperationException(
                $"The tools' pack under '{ToolsScreen.PackFolder}' did not load: {load.Errors[0].Message}");
        }

        return new ToolsScreen(
            screens,
            themes,
            time ?? new TimeControls(host),
            run,
            change,
            new StateQueries(host),
            inTheBackground: null,
            scrubbing);
    }

    /// <summary>
    /// Opens the tools the way a developer does: the key their own pack binds, pressed and let go again,
    /// with a frame for each. <paramref name="runAFrame"/> is the scene's own frame; a press still standing
    /// when the measured frames begin would close them again.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The pack was loaded without its key reaching the host's bindings, or the tools did not open on it.
    /// </exception>
    internal static void OpenOnTheirOwnKey(GameHost host, ToolsScreen tools, Action runAFrame)
    {
        if (!host.Bindings.TryKey(DevelopmentTools.OpenAction, out var key))
        {
            throw new InvalidOperationException(
                "The tools' pack was loaded without the key they open on reaching the host's bindings.");
        }

        host.Injection.PressKey(key);
        runAFrame();
        host.Injection.ReleaseKey(key);
        runAFrame();
        if (!tools.IsOpen)
        {
            throw new InvalidOperationException("The tools did not open on the key their pack binds.");
        }
    }
}
