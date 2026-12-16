// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.FloatMath;

namespace Economicon.Cli;

/// <summary>
/// The <c>decimal-math-double</c> scenario: a tick that does nothing but
/// <see cref="CallsPerFunctionPerTick"/> calls to each of the eleven <see cref="double"/> functions of the
/// engine's float math, over arguments drawn before the timing in the ranges the planet simulation reaches.
/// It reaches them only through the library's public API, as a mod does. Public so the tests and the suite
/// can run it, as <see cref="DMathLoad"/> is.
/// </summary>
public sealed class FMathDoubleLoad
{
    /// <summary>
    /// The calls one tick makes to each of the eleven functions, 110,000 calls in all
    /// (work/m2-decimal-math/goal.md, <c>Performance</c>).
    /// </summary>
    public const int CallsPerFunctionPerTick = 10_000;

    /// <summary>The width the scenario's times are reported under, beside each function's name.</summary>
    public const string Width = "double";

    private const int Functions = 11;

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

    private readonly TimeProvider _time;
    private readonly int _callsPerFunctionPerTick;
    private readonly int _warmUpTicks;
    private readonly int _measuredTicks;

    // One row of tick times for each function, in the order the tick calls them, and one array of arguments
    // for each kind of argument the eleven take.
    private readonly long[][] _times;
    private readonly double[] _exponents;
    private readonly double[] _logarithmArguments;
    private readonly double[] _base10Arguments;
    private readonly double[] _powerBases;
    private readonly double[] _powerExponents;
    private readonly double[] _angles;
    private readonly double[] _units;
    private readonly double[] _opposites;
    private readonly double[] _adjacents;

    /// <summary>
    /// A load for a pass of <paramref name="warmUpTicks"/> warm-up ticks and
    /// <paramref name="measuredTicks"/> measured ones, each of <paramref name="callsPerFunctionPerTick"/>
    /// calls to each function. The arguments are drawn here, outside the pass's own byte count, and read in
    /// the same order at any size.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="time"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A pass of no ticks or a tick of no calls measures nothing.</exception>
    public FMathDoubleLoad(TimeProvider time, int warmUpTicks, int measuredTicks, int callsPerFunctionPerTick)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfNegative(warmUpTicks);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(measuredTicks);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(callsPerFunctionPerTick);

        _time = time;
        _callsPerFunctionPerTick = callsPerFunctionPerTick;
        _warmUpTicks = warmUpTicks;
        _measuredTicks = measuredTicks;

        _times = new long[Functions][];
        for (var function = 0; function < _times.Length; function++)
        {
            _times[function] = new long[measuredTicks];
        }

        var state = Seed;
        var calls = callsPerFunctionPerTick;
        _exponents = LoadArguments.Uniform(ref state, calls, SmallestExponent, LargestExponent);
        _logarithmArguments =
            LoadArguments.LogUniform(ref state, calls, SmallestLogarithmArgument, LargestLogarithmArgument);
        _base10Arguments = LoadArguments.LogUniform(ref state, calls, SmallestBase10Argument, LargestBase10Argument);
        _powerBases = LoadArguments.LogUniform(ref state, calls, SmallestPowerBase, LargestPowerBase);
        _powerExponents = LoadArguments.Uniform(ref state, calls, SmallestPowerExponent, LargestPowerExponent);
        _angles = LoadArguments.Uniform(ref state, calls, -LargestAngle, LargestAngle);
        _units = LoadArguments.Uniform(ref state, calls, SmallestUnit, LargestUnit);
        _opposites = LoadArguments.Uniform(ref state, calls, SmallestUnit, LargestUnit);
        _adjacents = LoadArguments.Uniform(ref state, calls, SmallestUnit, LargestUnit);
    }

    /// <summary>
    /// The raw bits of every result the ticks so far returned, summed as they came and wrapping where the sum
    /// passes a <see cref="long"/>; zero until the first tick. Read after a pass to prove the pass ran:
    /// nothing in the loop can be dropped while its sum leaves the method.
    /// </summary>
    public long Accumulated { get; private set; }

    /// <summary>
    /// What each function cost on each measured tick, in the host clock's own units and in the order the tick
    /// calls them: what a report reads a function's median, 99th percentile and maximum off.
    /// </summary>
    public IReadOnlyList<ScenarioSystemTimes> FunctionTimes() =>
    [
        TimesOf<Exponential>(),
        TimesOf<Logarithm>(),
        TimesOf<Base10Logarithm>(),
        TimesOf<Power>(),
        TimesOf<Sine>(),
        TimesOf<Cosine>(),
        TimesOf<Tangent>(),
        TimesOf<SineAndCosine>(),
        TimesOf<ArcSine>(),
        TimesOf<ArcCosine>(),
        TimesOf<AngleOfAVector>(),
    ];

    /// <summary>
    /// Calls each of the eleven functions the tick's number of times over its own arguments, times each
    /// function's calls on the host clock, and folds the raw bits of every result onto
    /// <see cref="Accumulated"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The pass has no room for the tick's times.</exception>
    public void RunTick(long tick)
    {
        // Where a measured tick's times are kept, and below zero for a warm-up tick, which is run and timed
        // the same way and kept out of the times a report reads.
        var measured = tick - _warmUpTicks;
        if (measured >= _measuredTicks)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tick),
                tick,
                $"The pass runs {_warmUpTicks} warm-up ticks and {_measuredTicks} measured ones, so it has no room for this tick's times.");
        }

        // The property is read and written once a tick: the calls accumulate in a local, so the loops measure
        // the functions and not a property.
        var at = (int)measured;
        var accumulated = Accumulated;
        accumulated = Time<Exponential>(at, accumulated);
        accumulated = Time<Logarithm>(at, accumulated);
        accumulated = Time<Base10Logarithm>(at, accumulated);
        accumulated = Time<Power>(at, accumulated);
        accumulated = Time<Sine>(at, accumulated);
        accumulated = Time<Cosine>(at, accumulated);
        accumulated = Time<Tangent>(at, accumulated);
        accumulated = Time<SineAndCosine>(at, accumulated);
        accumulated = Time<ArcSine>(at, accumulated);
        accumulated = Time<ArcCosine>(at, accumulated);
        Accumulated = Time<AngleOfAVector>(at, accumulated);
    }

    private long Time<TFunction>(int at, long accumulated)
        where TFunction : IFunctionOfTheLoad
    {
        var calls = _callsPerFunctionPerTick;
        var fold = 0L;
        var start = _time.GetTimestamp();
        for (var call = 0; call < calls; call++)
        {
            fold = unchecked(fold + TFunction.Fold(this, call));
        }

        var elapsed = _time.GetTimestamp() - start;
        if (at >= 0)
        {
            _times[TFunction.Slot][at] = elapsed;
        }

        return unchecked(accumulated + fold);
    }

    private ScenarioSystemTimes TimesOf<TFunction>()
        where TFunction : IFunctionOfTheLoad =>
        new(TFunction.Name, Width, _times[TFunction.Slot]);

    /// <summary>
    /// One function of the load. The timed loop takes it as a type argument rather than a delegate, so the
    /// compiler writes a loop of its own for each function and the call itself inlines: a delegate would cost
    /// an indirect call on every one of the tick's calls, which is as much as some of these functions cost.
    /// </summary>
    private interface IFunctionOfTheLoad
    {
        /// <summary>The function's name in a report, in the <c>pack:name</c> form every ID takes.</summary>
        public static abstract string Name { get; }

        /// <summary>Which row of the load's tick times the function's own times are kept in.</summary>
        public static abstract int Slot { get; }

        /// <summary>The bits of what the function answers for the call numbered <paramref name="call"/>.</summary>
        public static abstract long Fold(FMathDoubleLoad load, int call);
    }

    private readonly struct Exponential : IFunctionOfTheLoad
    {
        public static string Name => "engine:exp";

        public static int Slot => 0;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Exp(load._exponents[call]));
    }

    private readonly struct Logarithm : IFunctionOfTheLoad
    {
        public static string Name => "engine:log";

        public static int Slot => 1;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Log(load._logarithmArguments[call]));
    }

    private readonly struct Base10Logarithm : IFunctionOfTheLoad
    {
        public static string Name => "engine:log10";

        public static int Slot => 2;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Log10(load._base10Arguments[call]));
    }

    private readonly struct Power : IFunctionOfTheLoad
    {
        public static string Name => "engine:pow";

        public static int Slot => 3;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Pow(load._powerBases[call], load._powerExponents[call]));
    }

    private readonly struct Sine : IFunctionOfTheLoad
    {
        public static string Name => "engine:sin";

        public static int Slot => 4;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Sin(load._angles[call]));
    }

    private readonly struct Cosine : IFunctionOfTheLoad
    {
        public static string Name => "engine:cos";

        public static int Slot => 5;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Cos(load._angles[call]));
    }

    private readonly struct Tangent : IFunctionOfTheLoad
    {
        public static string Name => "engine:tan";

        public static int Slot => 6;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Tan(load._angles[call]));
    }

    private readonly struct SineAndCosine : IFunctionOfTheLoad
    {
        public static string Name => "engine:sincos";

        public static int Slot => 7;

        public static long Fold(FMathDoubleLoad load, int call)
        {
            var (sine, cosine) = FMath.SinCos(load._angles[call]);
            return unchecked(BitConverter.DoubleToInt64Bits(sine) + BitConverter.DoubleToInt64Bits(cosine));
        }
    }

    private readonly struct ArcSine : IFunctionOfTheLoad
    {
        public static string Name => "engine:asin";

        public static int Slot => 8;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Asin(load._units[call]));
    }

    private readonly struct ArcCosine : IFunctionOfTheLoad
    {
        public static string Name => "engine:acos";

        public static int Slot => 9;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Acos(load._units[call]));
    }

    private readonly struct AngleOfAVector : IFunctionOfTheLoad
    {
        public static string Name => "engine:atan2";

        public static int Slot => 10;

        public static long Fold(FMathDoubleLoad load, int call) =>
            BitConverter.DoubleToInt64Bits(FMath.Atan2(load._opposites[call], load._adjacents[call]));
    }
}
