// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.FloatMath;
using Economicon.Sim;

namespace TestMod.Authority;

/// <summary>
/// Lays down the ice and the glaciers in the world's first tick, then melts both every tick after it. How
/// much of a cell's ice a tick takes comes out of the engine's decimal maths, which this mod reaches by
/// referencing the library a game references and registering nothing at all: every <c>double</c> function it
/// offers has a hand in the share, so the ice this writes is what shows a mod can use them
/// (work/m2-decimal-math/goal.md, "A mod can use it").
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

    // The mod's year: eight ticks to the turn, so even a short run passes through several seasons. A whole
    // turn is written out because the authority tier builds its angles from the four operations and a square
    // root, and a literal is the one place a turn may come from.
    private const double TicksAYear = 8.0;
    private const double ATurn = 6.283185307179586;
    private const double SeasonATick = ATurn / TicksAYear;

    // How far the sun leans off straight overhead at midsummer, as a share of a right angle's sine: a half
    // keeps the arguments of the inverse functions well inside the range they are defined on.
    private const double Tilt = 0.5;

    // The sun's bearing scaled into a quarter turn before its tangent is taken, which is where a tangent
    // still answers with a slant rather than running away.
    private const double OfABearing = 0.25;

    // How much warmer the sun at its highest is than at its lowest, and the curve along which that warmth
    // wears ice down.
    private const double WarmthAtNoon = 0.5;
    private const double WearsAlong = 0.75;

    // The thaw a cell gets whatever the season, in the units the terms of the share are summed in. It is
    // large enough that the sum stays positive through every season, so the clamp below is the guard it was
    // put there to be rather than the answer.
    private const double ThawEverySeason = 2.0;

    // The share of a cell's ice one unit of thaw melts, and the most a tick may ever melt. The melt is a
    // share of what is there and the snow is added after it, so the ice stays a depth however far the
    // functions move.
    private const double SharePerThaw = 0.05;
    private const double MostOfTheIce = 0.5;

    public void Run(in SystemContext context)
    {
        var depths = ice.Write<double>(ThawModule.IceColumn);
        if (context.Tick == 0)
        {
            Laid(depths, in context);
            return;
        }

        // Once a tick, not once a cell: the weather is the same over a grid this size, and eleven
        // transcendental functions a cell would be a cost the mod has no reason to pay.
        var melted = MeltShareOf(context.Tick * SeasonATick);
        for (var cell = 0; cell < depths.Length; cell++)
        {
            depths[cell] = (depths[cell] * (Retained - melted)) + Snowfall;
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

    // How much of a cell's ice the season takes, between none of it and half. The season gives a sine and a
    // cosine, those give the sun's bearing, height and slant, the warmth that follows them is read through
    // the logarithms and the power, and the sum of all of it is a share.
    private static double MeltShareOf(double season)
    {
        var (sine, cosine) = FMath.SinCos(season);
        var bearing = FMath.Atan2(sine, cosine);
        var height = FMath.Asin(sine * Tilt) + FMath.Acos(cosine * Tilt);
        var slant = FMath.Tan(bearing * OfABearing);
        var warmth = FMath.Exp(sine * WarmthAtNoon);
        var thaw = FMath.Log(warmth) + FMath.Log10(height);
        var noon = FMath.Sin(bearing) * FMath.Cos(bearing);
        var wear = FMath.Pow(warmth, WearsAlong);
        var share = (thaw + noon + slant + wear + ThawEverySeason) * SharePerThaw;
        return double.Clamp(share, 0.0, MostOfTheIce);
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
