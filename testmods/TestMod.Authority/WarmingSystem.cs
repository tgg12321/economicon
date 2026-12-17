// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace TestMod.Authority;

/// <summary>Warms every reading by a step each tick, so the store this module registers changes.</summary>
public sealed class WarmingSystem(TableStore readings) : ISystem
{
    private const long Step = 1;

    public void Run(in SystemContext context)
    {
        var warmed = readings.Write<long>(ClimateModule.Column);
        for (var reading = 0; reading < warmed.Length; reading++)
        {
            warmed[reading] += Step;
        }
    }
}
