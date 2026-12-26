// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;

namespace IdleGame.Soak;

/// <summary>
/// A load of the game's content as a host hands it to a world: the defs and the rules compiled with them,
/// which an upgrade's effects are part of. Read once for a whole soak, so sixteen seeds read the pack's
/// files once between them rather than once each.
/// </summary>
/// <param name="Defs">Every def the load read, numbered as the packs' order numbers them.</param>
/// <param name="Rules">The rules and effects the load compiled, against the game's registered values.</param>
internal readonly record struct GameContent(DefDatabase Defs, CompiledRules Rules)
{
    /// <summary>
    /// The game's own pack, loaded the way a mod's is, with whatever packs follow it named by their folder.
    /// </summary>
    /// <exception cref="InvalidOperationException">A pack did not load, with what each refusal said.</exception>
    internal static GameContent Of(IModule[] modules, params string[] folders)
    {
        ArgumentNullException.ThrowIfNull(modules);

        using var packs = PackSet.Open([IdlePack.Folder, .. folders]);
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules));
        return new GameContent(
            load.Database
                ?? throw new InvalidOperationException(
                    "The idle game's content did not load: " + string.Join("; ", load.Errors)),
            load.Rules);
    }
}
