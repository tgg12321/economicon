// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;

namespace IdleGame.Soak;

/// <summary>
/// A load of the game's content as a host hands it to a world: the defs and the rules compiled with them,
/// which an upgrade's effects are part of, and the fingerprint of the load and its packs together. Read once
/// for a whole soak, so sixteen seeds read the pack's files once between them rather than once each.
/// </summary>
/// <param name="Defs">Every def the load read, numbered as the packs' order numbers them.</param>
/// <param name="Rules">The rules and effects the load compiled, against the game's registered values.</param>
/// <param name="Fingerprint">
/// What the load was made of, as a replay of a soaked seed records it: a playback on other content is
/// refused by it, so a failure bundle the soak leaves can only be played back against the game it was
/// played on.
/// </param>
internal readonly record struct GameContent(
    DefDatabase Defs, CompiledRules Rules, ContentFingerprint Fingerprint)
{
    /// <summary>
    /// The game's own pack, loaded the way a mod's is, with whatever packs follow it named by their folder.
    /// The folders are named rather than defaulted, because a caller that forgot them is a soak that can
    /// only ever play the base game.
    /// </summary>
    /// <exception cref="InvalidOperationException">A pack did not load, with what each refusal said.</exception>
    internal static GameContent Of(IModule[] modules, string[] folders)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(folders);

        using var packs = PackSet.Open([IdlePack.Folder, .. folders]);
        var defTypes = ModuleDefTypes.Of(modules);
        var load = ContentLoad.Of(packs, defTypes, ModuleRuleValues.Of(modules));
        return new GameContent(
            load.Database
                ?? throw new InvalidOperationException(
                    "The idle game's content did not load: " + string.Join("; ", load.Errors)),
            load.Rules,

            // Taken here and not where a bundle is written, because a fingerprint is of the load and the
            // packs together and the pack set is only open inside this method (ContentFingerprint.Of). No
            // code part: the packs a soak loads are files, and a pack carrying code would need its module
            // handed in on the command line, which the soak does not take.
            ContentFingerprint.Of(load, packs, defTypes, Fingerprinted(modules), []));
    }

    private static FingerprintedModule[] Fingerprinted(IModule[] modules)
    {
        var listed = new FingerprintedModule[modules.Length];
        for (var order = 0; order < modules.Length; order++)
        {
            listed[order] = new FingerprintedModule(modules[order].Id, modules[order].Version);
        }

        return listed;
    }
}
