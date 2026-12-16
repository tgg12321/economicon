// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.FloatMath;

namespace Economicon.Cli;

/// <summary>
/// Draws the argument arrays a benchmark load reads: a load whose functions cost tens of nanoseconds a call
/// generates its arguments once, before the timing, so a tick measures the function and not the drawing
/// (work/m2-decimal-math/goal.md, <c>Performance</c>).
/// </summary>
internal static class LoadArguments
{
    // The 53 high bits of a state read as a value in [0, 1): 53 is what a double holds exactly, and the high
    // bits are the ones worth drawing from (LoadGenerator).
    private const double OneOverTwoToThe53 = 1.0 / 9007199254740992.0;

    /// <summary>
    /// <paramref name="count"/> draws spread evenly over <c>[low, high)</c>, each from a step of its own.
    /// </summary>
    public static double[] Uniform(ref ulong state, int count, double low, double high)
    {
        var arguments = new double[count];
        var width = high - low;
        for (var at = 0; at < arguments.Length; at++)
        {
            arguments[at] = low + (width * Unit(ref state));
        }

        return arguments;
    }

    /// <summary>
    /// <paramref name="count"/> draws spread evenly over the exponents of <c>[low, high)</c>, so that every
    /// power of ten in the range gets as many arguments as every other: the shape a range the simulation
    /// reads over several orders of magnitude has. Both ends must be above zero.
    /// </summary>
    public static double[] LogUniform(ref ulong state, int count, double low, double high)
    {
        // Drawn through this library's own logarithm and exponential rather than the system's, so the
        // arguments - and the fold of the results a pass reports - are the same bits on every machine.
        var arguments = Uniform(ref state, count, FMath.Log(low), FMath.Log(high));
        for (var at = 0; at < arguments.Length; at++)
        {
            arguments[at] = FMath.Exp(arguments[at]);
        }

        return arguments;
    }

    /// <summary>The same arguments at single precision, for the load that times the <c>float</c> functions.</summary>
    public static float[] AsSingles(double[] arguments)
    {
        var singles = new float[arguments.Length];
        for (var at = 0; at < singles.Length; at++)
        {
            singles[at] = (float)arguments[at];
        }

        return singles;
    }

    private static double Unit(ref ulong state)
    {
        state = LoadGenerator.Next(state);
        return (state >> 11) * OneOverTwoToThe53;
    }
}
