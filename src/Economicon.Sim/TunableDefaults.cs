// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The starting values the loaded content gives a world's tunables, read once when the world is built: one
/// def per tunable, looked up as each module registers one, so a module's own default stands only where no
/// loaded pack names that tunable (design section 9, goal.md T5).
/// </summary>
/// <remarks>
/// A default for a tunable no module of this world registered is kept and never asked for, rather than
/// refused: a pack cannot know which modules a host hands in, and a game's base pack gives defaults for
/// tunables of modules that only some of its worlds run (work/m3-world-content/questions.md, A8). Looked up
/// by ID and enumerated by nothing, so the order the defs were read in cannot reach the world's state (the
/// determinism rule); the analyzer refuses an enumeration of it.
/// </remarks>
internal sealed class TunableDefaults
{
    private readonly Dictionary<NamespacedId, TunableDefault> _byTunable = [];

    /// <summary>Reads every tunable-default def of <paramref name="defs"/>, of both kinds of value.</summary>
    /// <exception cref="WorldLoadException">
    /// A def names a tunable that is not a <c>pack:name</c>, or two defs give one tunable a default.
    /// </exception>
    internal TunableDefaults(DefDatabase defs)
    {
        var whole = defs.AllOf<TunableDefaultWholeDef>();
        for (var i = 0; i < whole.Length; i++)
        {
            Take(whole[i].Id, whole[i].Def.Tunable, whole[i].Def.Value, TunableValueType.Whole);
        }

        var steps = defs.AllOf<TunableDefaultFixedDef>();
        for (var i = 0; i < steps.Length; i++)
        {
            Take(steps[i].Id, steps[i].Def.Tunable, steps[i].Def.Value.Raw, TunableValueType.Fixed);
        }
    }

    /// <summary>The default the content gives <paramref name="tunable"/>, where a def names it.</summary>
    internal bool TryGet(NamespacedId tunable, out TunableDefault given) =>
        _byTunable.TryGetValue(tunable, out given);

    private void Take(NamespacedId def, string tunable, long value, TunableValueType type)
    {
        // Read rather than thrown from the ID itself, so the message names the def the modder has to fix and
        // not only the text (the moddability rule).
        if (NamespacedId.ReasonItIsNotAnId(tunable) is { } reason)
        {
            throw new WorldLoadException(
                $"Def '{def}' gives a default to tunable '{tunable}', which is not a 'pack:name': {reason}.");
        }

        var id = new NamespacedId(tunable);
        if (_byTunable.TryGetValue(id, out var already))
        {
            // The two defs in ID order: what a host prints may not depend on which def was read first.
            var first = already.Def <= def ? already.Def : def;
            var second = already.Def <= def ? def : already.Def;
            throw new WorldLoadException(
                $"Defs '{first}' and '{second}' both give tunable '{id}' a default: a tunable takes its "
                + "starting value from one def, so patch or replace that def rather than adding a second.");
        }

        _byTunable.Add(id, new TunableDefault(value, type, def));
    }
}
