// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The upgrades of a world: one row each, holding whether the player owns it, and the effects every owned
/// one lays over the game's numbers each tick. The effects are the content's own, compiled at load against
/// the rule values the game binds to its stores, so a pack adds an upgrade with no code.
/// </summary>
internal sealed class Upgrades
{
    private readonly TableStore _owned;
    private readonly long[] _cost;
    private readonly LaidEffects _effects;

    /// <summary>Reads every upgrade the content holds and the effects each of them carries.</summary>
    /// <param name="builder">The world being built, whose defs and compiled rules the upgrades come from.</param>
    /// <param name="owned">The store holding whether each upgrade is owned, one row per upgrade.</param>
    /// <param name="targets">Each rule value the game binds that an upgrade may change, and how many rows it has.</param>
    /// <exception cref="ArgumentException">
    /// An upgrade changes a value this game does not bind to a store of its own. The message names the
    /// upgrade and the value.
    /// </exception>
    internal Upgrades(ModuleBuilder builder, TableStore owned, (string Value, int Rows)[] targets)
    {
        _owned = owned;
        var defs = builder.Defs.AllOf<UpgradeDef>();
        _cost = new long[defs.Length];
        var rowOfDef = new Dictionary<NamespacedId, int>(defs.Length);
        for (var row = 0; row < defs.Length; row++)
        {
            _cost[row] = defs[row].Def.Cost;
            rowOfDef[defs[row].Id] = row;
        }

        _effects = new LaidEffects(builder, "upgrade", rowOfDef, targets);
    }

    /// <summary>How many upgrades the loaded content holds.</summary>
    internal int Count => _cost.Length;

    /// <summary>What buying the upgrade in <paramref name="upgrade"/> costs.</summary>
    internal long Cost(int upgrade) => _cost[upgrade];

    /// <summary>Whether the player already owns the upgrade in <paramref name="upgrade"/>.</summary>
    internal bool Owns(int upgrade) => _owned.Read<long>(IdleModule.UpgradeOwned)[upgrade] != 0;

    /// <summary>Records that the player owns the upgrade in <paramref name="upgrade"/>, for the rest of the run.</summary>
    internal void Buy(int upgrade) => _owned.Write<long>(IdleModule.UpgradeOwned)[upgrade] = 1;

    /// <summary>Gives up every upgrade the player owns: they are bought for a run, not for good.</summary>
    internal void Forget() => _owned.Write<long>(IdleModule.UpgradeOwned).Clear();

    /// <summary>
    /// Lays every owned upgrade's effects over the game's numbers, in the order the load read them, on
    /// numbers the caller has already written back to what the content says they are without upgrades.
    /// </summary>
    internal void Apply(in SystemContext context)
    {
        var owned = _owned.Read<long>(IdleModule.UpgradeOwned);
        foreach (ref readonly var effect in _effects.All)
        {
            if (owned[effect.Carrier] != 0)
            {
                _effects.Lay(in context, in effect, times: 1);
            }
        }
    }
}
