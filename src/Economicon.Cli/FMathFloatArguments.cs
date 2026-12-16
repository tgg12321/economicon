// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The arguments one tick of <see cref="FMathFloatLoad"/> calls each function over, drawn from one seed in
/// the ranges the planet simulation's single-precision call sites reach. They are drawn before any timing and
/// read in the same order at any size, so a pass's arguments are the same from one run to the next and the
/// comparison against the system's own functions measures both over exactly these numbers.
/// The double-precision ones are <see cref="FMathDoubleArguments"/>.
/// </summary>
internal sealed class FMathFloatArguments
{
    // The double load's seed, so the two scenarios' arguments start alike and a reader comparing their times
    // is comparing the widths and not the draws.
    private const ulong Seed = 1;

    // The ranges T1 read from the planet simulation's own single-precision call sites (progress.md, T1). The
    // logarithm's is far narrower than the double one's: every float site reads a count of cells or a
    // distance in them. The base-ten logarithm is guarded above zero alone there, so it keeps the double
    // range, which is the part of it a result worth reading comes from.
    private const double SmallestExponent = -27.6;
    private const double LargestExponent = 6.9;
    private const double SmallestLogarithmArgument = 1;
    private const double LargestLogarithmArgument = 801;
    private const double SmallestBase10Argument = 1;
    private const double LargestBase10Argument = 1e7;
    private const double SmallestPowerBase = 0.0036;
    private const double LargestPowerBase = 36_000;
    private const double SmallestPowerExponent = -3;
    private const double LargestPowerExponent = 2;
    private const double LargestAngle = 2 * double.Pi;
    private const double SmallestUnit = -1;
    private const double LargestUnit = 1;

    /// <summary>Draws <paramref name="calls"/> arguments of each kind the seven functions take.</summary>
    public FMathFloatArguments(int calls)
    {
        // Drawn at double precision and narrowed, so that a range the draw spreads over the exponents is
        // spread by the same arithmetic in both loads.
        var state = Seed;
        Exponents = LoadArguments.AsSingles(
            LoadArguments.Uniform(ref state, calls, SmallestExponent, LargestExponent));
        LogarithmArguments = LoadArguments.AsSingles(
            LoadArguments.LogUniform(ref state, calls, SmallestLogarithmArgument, LargestLogarithmArgument));
        Base10Arguments = LoadArguments.AsSingles(
            LoadArguments.LogUniform(ref state, calls, SmallestBase10Argument, LargestBase10Argument));
        PowerBases = LoadArguments.AsSingles(
            LoadArguments.LogUniform(ref state, calls, SmallestPowerBase, LargestPowerBase));
        PowerExponents = LoadArguments.AsSingles(
            LoadArguments.Uniform(ref state, calls, SmallestPowerExponent, LargestPowerExponent));
        Angles = LoadArguments.AsSingles(LoadArguments.Uniform(ref state, calls, -LargestAngle, LargestAngle));
        Units = LoadArguments.AsSingles(LoadArguments.Uniform(ref state, calls, SmallestUnit, LargestUnit));
    }

    /// <summary>What the exponential is raised by.</summary>
    public float[] Exponents { get; }

    /// <summary>What the natural logarithm is taken of.</summary>
    public float[] LogarithmArguments { get; }

    /// <summary>What the base ten logarithm is taken of.</summary>
    public float[] Base10Arguments { get; }

    /// <summary>The bases a power is raised from, each with the exponent of the same call.</summary>
    public float[] PowerBases { get; }

    /// <summary>The exponents those bases are raised to.</summary>
    public float[] PowerExponents { get; }

    /// <summary>The angles the sine and cosine are taken of.</summary>
    public float[] Angles { get; }

    /// <summary>The cosines an angle is read back from.</summary>
    public float[] Units { get; }
}
