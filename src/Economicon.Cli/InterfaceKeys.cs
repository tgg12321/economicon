// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Platform;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The engine's own interface keys, loaded from the pack they ship in (<c>economicon.ui</c>) exactly as a
/// game's load order holds them: no file here names a key, so a pack that moved one moves it for the scenes
/// too (goal.md of m5-keyboard-text-entry, <c>Approach</c>, "Default keys").
/// </summary>
internal static class InterfaceKeys
{
    /// <summary>The folder the pack travels in beside the binary.</summary>
    private static string ThePack => Path.Combine(AppContext.BaseDirectory, "packs", "economicon.ui");

    /// <summary>
    /// The bindings a scene resolves its keys through, loaded through the two public calls a game's content
    /// goes through. Loading happens in a scene's start and is not timed.
    /// </summary>
    /// <exception cref="InvalidOperationException">The engine's own pack did not load.</exception>
    public static InputBindings Loaded()
    {
        var bindings = new InputBindings();
        using var packs = PackSet.Open([ThePack]);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(new InputFrameModule()), new RuleValueCatalogue([]), bindings.Load);
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                $"The engine's interface pack under '{ThePack}' did not load: {load.Errors[0]}");
        }

        return bindings;
    }
}
