// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.FloatMath;
using Economicon.Sim;

namespace Economicon.Authority;

/// <summary>
/// Raises the ground and the sites in the world's first tick, then erodes both every tick after it. How fast
/// a site wears down comes out of the engine's decimal maths: every <c>float</c> function it offers has a
/// hand in the share a tick takes, so the rates this writes are what show the engine's own tier A code
/// reaching the functions through the same public library a mod uses (work/m2-decimal-math/goal.md).
/// </summary>
internal sealed class ErosionSystem(
    TableStore field, Component<float> rate, Archetype site, EntityQuery sites) : ISystem
{
    // The ground the first tick raises: a dome of this height at the middle of the grid, falling by this
    // much per squared cell of distance from it, so a picture of the grid shows a hill rather than a ramp.
    // The fall is squared distance alone, with no root, because a dome needs none.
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

    // The load's year: eight ticks to the turn, so even a short run passes through several seasons. A whole
    // turn is written out because the authority tier builds its angles from the four operations and a square
    // root, and a literal is the one place a turn may come from.
    private const float TicksAYear = 8f;
    private const float ATurn = 6.2831855f;
    private const float SeasonATick = ATurn / TicksAYear;

    // How far the sun leans off straight overhead at midsummer, as a share of a right angle's cosine: a half
    // keeps the argument of the inverse cosine well inside the range it is defined on.
    private const float Tilt = 0.5f;

    // How much warmer the sun at its highest is than at its lowest, and the curve along which that warmth
    // wears rock down.
    private const float WarmthAtNoon = 0.5f;
    private const float WearsAlong = 0.75f;

    // The weathering a site gets whatever the season, in the units the terms of the share are summed in. It
    // is large enough that the sum stays positive through every season, so the clamp below is the guard it
    // was put there to be rather than the answer.
    private const float WeathersEverySeason = 2f;

    // The share of a site's rate one unit of weathering takes, and the most a tick may ever take. The share
    // comes off what is there and the weathering is added after it, so a rate stays a rate however far the
    // functions move.
    private const float SharePerWeathering = 0.05f;
    private const float MostOfTheRate = 0.5f;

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

        // Once a tick, not once a site: the weather is the same over a grid this size, and seven
        // transcendental functions a site would be a cost the load has no reason to pay.
        var weathered = WeatheredShareOf(context.Tick * SeasonATick);
        foreach (var table in sites)
        {
            var rates = rate.Write(table);
            for (var row = 0; row < rates.Length; row++)
            {
                rates[row] = (rates[row] * (Easing - weathered)) + Weathering;
            }
        }
    }

    // How much of a site's wear rate the season takes, between none of it and half. The season gives a sine
    // and a cosine, the cosine gives the sun's height, and the warmth that follows is read through the
    // logarithms and the power.
    private static float WeatheredShareOf(float season)
    {
        var sine = FMath.Sin(season);
        var cosine = FMath.Cos(season);
        var height = FMath.Acos(cosine * Tilt);
        var warmth = FMath.Exp(sine * WarmthAtNoon);
        var wear = FMath.Log(warmth) + FMath.Log10(height);
        var hardness = FMath.Pow(warmth, WearsAlong);
        var share = (wear + hardness + WeathersEverySeason) * SharePerWeathering;
        return float.Clamp(share, 0f, MostOfTheRate);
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
