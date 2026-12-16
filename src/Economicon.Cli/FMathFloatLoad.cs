// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.FloatMath;

namespace Economicon.Cli;

/// <summary>
/// The <c>decimal-math-float</c> scenario: a tick that does nothing but
/// <see cref="CallsPerFunctionPerTick"/> calls to each of the seven <see cref="float"/> functions of the
/// engine's float math, over arguments drawn before the timing in the ranges the planet simulation reaches.
/// The double-precision eleven are <see cref="FMathDoubleLoad"/>'s.
/// </summary>
public sealed class FMathFloatLoad
{
    /// <summary>
    /// The calls one tick makes to each of the seven functions, 70,000 calls in all
    /// (work/m2-decimal-math/goal.md, <c>Performance</c>).
    /// </summary>
    public const int CallsPerFunctionPerTick = 10_000;

    /// <summary>The width the scenario's times are reported under, beside each function's name.</summary>
    public const string Width = "float";

    private const int Functions = 7;

    private readonly TimeProvider _time;
    private readonly int _callsPerFunctionPerTick;
    private readonly int _warmUpTicks;
    private readonly int _measuredTicks;

    // One row of tick times for each function, in the order the tick calls them, beside the arguments the
    // seven are called over.
    private readonly long[][] _times;
    private readonly FMathFloatArguments _arguments;

    /// <summary>
    /// A load for a pass of <paramref name="warmUpTicks"/> warm-up ticks and
    /// <paramref name="measuredTicks"/> measured ones, each of <paramref name="callsPerFunctionPerTick"/>
    /// calls to each function. The arguments are drawn here, outside the pass's own byte count, and read in
    /// the same order at any size.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="time"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A pass of no ticks or a tick of no calls measures nothing.</exception>
    public FMathFloatLoad(TimeProvider time, int warmUpTicks, int measuredTicks, int callsPerFunctionPerTick)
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

        _arguments = new FMathFloatArguments(callsPerFunctionPerTick);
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
        TimesOf<ArcCosine>(),
    ];

    /// <summary>
    /// Calls each of the seven functions the tick's number of times over its own arguments, times each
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
        Accumulated = Time<ArcCosine>(at, accumulated);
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
    /// an indirect call on every one of the tick's calls, which is more than some of these functions cost.
    /// </summary>
    private interface IFunctionOfTheLoad
    {
        /// <summary>The function's name in a report, in the <c>pack:name</c> form every ID takes.</summary>
        public static abstract string Name { get; }

        /// <summary>Which row of the load's tick times the function's own times are kept in.</summary>
        public static abstract int Slot { get; }

        /// <summary>The bits of what the function answers for the call numbered <paramref name="call"/>.</summary>
        public static abstract long Fold(FMathFloatLoad load, int call);
    }

    private readonly struct Exponential : IFunctionOfTheLoad
    {
        public static string Name => "engine:exp";

        public static int Slot => 0;

        public static long Fold(FMathFloatLoad load, int call) =>
            BitConverter.SingleToInt32Bits(FMath.Exp(load._arguments.Exponents[call]));
    }

    private readonly struct Logarithm : IFunctionOfTheLoad
    {
        public static string Name => "engine:log";

        public static int Slot => 1;

        public static long Fold(FMathFloatLoad load, int call) =>
            BitConverter.SingleToInt32Bits(FMath.Log(load._arguments.LogarithmArguments[call]));
    }

    private readonly struct Base10Logarithm : IFunctionOfTheLoad
    {
        public static string Name => "engine:log10";

        public static int Slot => 2;

        public static long Fold(FMathFloatLoad load, int call) =>
            BitConverter.SingleToInt32Bits(FMath.Log10(load._arguments.Base10Arguments[call]));
    }

    private readonly struct Power : IFunctionOfTheLoad
    {
        public static string Name => "engine:pow";

        public static int Slot => 3;

        public static long Fold(FMathFloatLoad load, int call) =>
            BitConverter.SingleToInt32Bits(FMath.Pow(load._arguments.PowerBases[call], load._arguments.PowerExponents[call]));
    }

    private readonly struct Sine : IFunctionOfTheLoad
    {
        public static string Name => "engine:sin";

        public static int Slot => 4;

        public static long Fold(FMathFloatLoad load, int call) =>
            BitConverter.SingleToInt32Bits(FMath.Sin(load._arguments.Angles[call]));
    }

    private readonly struct Cosine : IFunctionOfTheLoad
    {
        public static string Name => "engine:cos";

        public static int Slot => 5;

        public static long Fold(FMathFloatLoad load, int call) =>
            BitConverter.SingleToInt32Bits(FMath.Cos(load._arguments.Angles[call]));
    }

    private readonly struct ArcCosine : IFunctionOfTheLoad
    {
        public static string Name => "engine:acos";

        public static int Slot => 6;

        public static long Fold(FMathFloatLoad load, int call) =>
            BitConverter.SingleToInt32Bits(FMath.Acos(load._arguments.Units[call]));
    }
}
