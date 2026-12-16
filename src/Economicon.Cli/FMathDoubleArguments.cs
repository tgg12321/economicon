// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The arguments one tick of <see cref="FMathDoubleLoad"/> calls each function over, drawn from one seed in
/// the ranges the planet simulation reaches. They are drawn before any timing and read in the same order at
/// any size, so a pass's arguments are the same from one run to the next and the comparison against the
/// system's own functions measures both over exactly these numbers.
/// </summary>
internal sealed class FMathDoubleArguments
{
    // One seed for every pass of every size, so a pass's arguments are the same from one run to the next and
    // the fold of its results is a number a test can pin.
    private const ulong Seed = 1;

    // The ranges T1 read from the planet simulation (progress.md, T1): calls outside them would measure parts
    // of these functions no game asks for. Where the simulation reaches several orders of magnitude the draws
    // are spread over the exponents rather than the values.
    private const double SmallestExponent = -27.6;
    private const double LargestExponent = 6.9;
    private const double SmallestLogarithmArgument = 1e-12;
    private const double LargestLogarithmArgument = 1e7;
    private const double SmallestBase10Argument = 1;
    private const double LargestBase10Argument = 1e7;
    private const double SmallestPowerBase = 0.0036;
    private const double LargestPowerBase = 36_000;

    // The exponents the simulation raises those bases to, from a cube root to a square. The largest result
    // either end reaches is 36,000 squared, so no pair overflows.
    private const double SmallestPowerExponent = -3;
    private const double LargestPowerExponent = 2;

    // Angles stay within a turn either way of zero: no argument the simulation hands the circular functions
    // goes above ten, and latitude reaches a quarter turn exactly, where the tangent is at its largest.
    private const double LargestAngle = 2 * double.Pi;

    // The sine or cosine an angle is read back from, and the legs an angle is read off, are both whole units.
    private const double SmallestUnit = -1;
    private const double LargestUnit = 1;

    /// <summary>Draws <paramref name="calls"/> arguments of each kind the eleven functions take.</summary>
    public FMathDoubleArguments(int calls)
    {
        var state = Seed;
        Exponents = LoadArguments.Uniform(ref state, calls, SmallestExponent, LargestExponent);
        LogarithmArguments =
            LoadArguments.LogUniform(ref state, calls, SmallestLogarithmArgument, LargestLogarithmArgument);
        Base10Arguments = LoadArguments.LogUniform(ref state, calls, SmallestBase10Argument, LargestBase10Argument);
        PowerBases = LoadArguments.LogUniform(ref state, calls, SmallestPowerBase, LargestPowerBase);
        PowerExponents = LoadArguments.Uniform(ref state, calls, SmallestPowerExponent, LargestPowerExponent);
        Angles = LoadArguments.Uniform(ref state, calls, -LargestAngle, LargestAngle);
        Units = LoadArguments.Uniform(ref state, calls, SmallestUnit, LargestUnit);
        Opposites = LoadArguments.Uniform(ref state, calls, SmallestUnit, LargestUnit);
        Adjacents = LoadArguments.Uniform(ref state, calls, SmallestUnit, LargestUnit);
    }

    /// <summary>What the exponential is raised by.</summary>
    public double[] Exponents { get; }

    /// <summary>What the natural logarithm is taken of.</summary>
    public double[] LogarithmArguments { get; }

    /// <summary>What the base ten logarithm is taken of.</summary>
    public double[] Base10Arguments { get; }

    /// <summary>The bases a power is raised from, each with the exponent of the same call.</summary>
    public double[] PowerBases { get; }

    /// <summary>The exponents those bases are raised to.</summary>
    public double[] PowerExponents { get; }

    /// <summary>The angles the sine, cosine and tangent are taken of.</summary>
    public double[] Angles { get; }

    /// <summary>The sines and cosines an angle is read back from.</summary>
    public double[] Units { get; }

    /// <summary>The opposite legs an angle is read off, each with the adjacent leg of the same call.</summary>
    public double[] Opposites { get; }

    /// <summary>The adjacent legs those angles are read off.</summary>
    public double[] Adjacents { get; }
}
