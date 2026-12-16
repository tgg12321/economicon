// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Authority;

/// <summary>
/// Raises the ground and the sites in the world's first tick, then erodes both every tick after it with the
/// arithmetic the authority tier allows: a multiply and an add per cell and per site, whose rounding is what
/// makes a run of this load worth comparing with itself.
/// </summary>
internal sealed class ErosionSystem(
    TableStore field, Component<float> rate, Archetype site, EntityQuery sites) : ISystem
{
    // The ground the first tick raises: a dome of this height at the middle of the grid, falling by this
    // much per squared cell of distance from it, so a picture of the grid shows a hill rather than a ramp.
    // The fall is squared distance alone, with no root, because the authority tier allows the basic
    // operations and DMath, and a dome needs neither.
    private const double PeakMetres = 128.0;
    private const double MetresPerSquaredCell = 0.25;

    // Metres a tick the first site wears down. Neither this nor what a tick leaves below is exact in
    // binary, so a run that rounded differently would show in the state hash.
    private const float MetresASiteWearsDown = 0.3f;

    // What a tick leaves: the share of the ground that survives it, the silt that settled, and the same two
    // for a rate, which eases off as the ground it wears thins.
    private const double Retained = 0.9;
    private const double Settled = 0.05;
    private const float Easing = 0.7f;
    private const float Weathering = 0.1f;

    public void Run(in SystemContext context)
    {
        var heights = field.Write<double>(DecimalLoadModule.HeightColumn);
        if (context.Tick == 0)
        {
            Raised(heights, in context);
            return;
        }

        for (var cell = 0; cell < heights.Length; cell++)
        {
            heights[cell] = (heights[cell] * Retained) + Settled;
        }

        foreach (var table in sites)
        {
            var rates = rate.Write(table);
            for (var row = 0; row < rates.Length; row++)
            {
                rates[row] = (rates[row] * Easing) + Weathering;
            }
        }
    }

    // The world's first tick: a dome of ground over the whole grid, and one site per rate, which the tick
    // after this one is the first to find in the query.
    private void Raised(Span<double> heights, in SystemContext context)
    {
        var middleColumn = (DecimalLoadModule.GridWidth - 1) / 2.0;
        var middleRow = (DecimalLoadModule.GridHeight - 1) / 2.0;
        for (var cell = 0; cell < heights.Length; cell++)
        {
            var fromMiddleAcross = (cell % DecimalLoadModule.GridWidth) - middleColumn;
            var fromMiddleDown = (cell / DecimalLoadModule.GridWidth) - middleRow;
            var squaredCells = (fromMiddleAcross * fromMiddleAcross) + (fromMiddleDown * fromMiddleDown);
            heights[cell] = PeakMetres - (squaredCells * MetresPerSquaredCell);
        }

        for (var raised = 0; raised < DecimalLoadModule.Sites; raised++)
        {
            context.Spawn(site).Set(rate, (raised + 1) * MetresASiteWearsDown);
        }
    }
}
