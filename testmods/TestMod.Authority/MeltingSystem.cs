// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace TestMod.Authority;

/// <summary>
/// Lays down the ice and the glaciers in the world's first tick, then melts both every tick after it with
/// the arithmetic the authority tier allows: a multiply and an add per cell and per glacier, whose rounding
/// is what makes a run of this module worth comparing with itself.
/// </summary>
public sealed class MeltingSystem(
    TableStore ice, Component<float> meltRate, Archetype glacier, EntityQuery glaciers) : ISystem
{
    // Metres of ice the cell at that index starts with, and metres a tick the first glacier melts: neither
    // is exact in binary, so a run that rounded differently would show in the state hash.
    private const double MetresPerCell = 0.1;
    private const float MetresAGlacierMelts = 0.3f;

    // What a tick leaves: the share of the ice that survives it, the snow that fell, and the same two for a
    // melt rate, which eases off as the ice it melts thins.
    private const double Retained = 0.9;
    private const double Snowfall = 0.05;
    private const float Easing = 0.7f;
    private const float Warming = 0.1f;

    public void Run(in SystemContext context)
    {
        var depths = ice.Write<double>(ThawModule.IceColumn);
        if (context.Tick == 0)
        {
            Laid(depths, in context);
            return;
        }

        for (var cell = 0; cell < depths.Length; cell++)
        {
            depths[cell] = (depths[cell] * Retained) + Snowfall;
        }

        foreach (var table in glaciers)
        {
            var rates = meltRate.Write(table);
            for (var row = 0; row < rates.Length; row++)
            {
                rates[row] = (rates[row] * Easing) + Warming;
            }
        }
    }

    // The world's first tick: every cell a depth of its own, and one glacier per melt rate, which the tick
    // after this one is the first to find in the query.
    private void Laid(Span<double> depths, in SystemContext context)
    {
        for (var cell = 0; cell < depths.Length; cell++)
        {
            depths[cell] = cell * MetresPerCell;
        }

        for (var laid = 0; laid < ThawModule.Glaciers; laid++)
        {
            context.Spawn(glacier).Set(meltRate, (laid + 1) * MetresAGlacierMelts);
        }
    }
}
