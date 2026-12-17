// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using Economicon.Sim.Tests;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Writes the special decimal values into both columns every tick, and in the world's first tick spawns one
/// drifting entity per value, so both the table store and both components hold values a save must not
/// normalise.
/// </summary>
internal sealed class DriftingSystem(
    TableStore drift, Component<double> rate, Component<float> narrowRate, Archetype drifting) : ISystem
{
    public void Run(in SystemContext context)
    {
        SpecialDecimals.Binary64.CopyTo(drift.Write<double>(DriftModule.WideColumn));
        SpecialDecimals.Binary32.CopyTo(drift.Write<float>(DriftModule.NarrowColumn));

        if (context.Tick > 0)
        {
            return;
        }

        for (var at = 0; at < SpecialDecimals.Count; at++)
        {
            var spawned = context.Spawn(drifting);
            spawned.Set(rate, SpecialDecimals.Binary64[at]);
            spawned.Set(narrowRate, SpecialDecimals.Binary32[at]);
        }
    }
}
