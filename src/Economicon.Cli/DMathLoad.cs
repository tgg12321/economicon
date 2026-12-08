// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The <c>dmath</c> scenario: a tick that does nothing but 25,000 calls each of <see cref="DMath.Sqrt"/>,
/// <see cref="DMath.Exp"/>, <see cref="DMath.Log"/> and <see cref="DMath.Pow"/>. It reaches them only through
/// Economicon.Core's public API, as a mod does. Public so the tests and the suite can run it, as
/// <see cref="DiagLoad"/> is.
/// </summary>
public sealed class DMathLoad
{
    /// <summary>
    /// The calls one tick makes to each of the four functions, 100,000 calls in all
    /// (work/m1-fixed-math/goal.md, <c>Performance</c>).
    /// </summary>
    public const int CallsPerFunctionPerTick = 25_000;


    // The arguments below are built so that no call can leave its function's accepted range, since a tick
    // that throws measures nothing (work/m1-fixed-math/progress.md, T15). Sqrt and Log take the whole range
    // they accept; Exp and Pow take a part of theirs, sized here.

    // The signed bits of a state Exp's argument keeps: 37 of them leave [-16, 16), inside the 21.487 above
    // which the exponential has no answer a Fixed64 holds (DMath.Exp).
    private const int BitsOfTheExponentialsArgument = 37;

    // Pow's base is one half plus up to two, so [0.5, 2.5) - the shape a ratio of prices has - and its
    // exponent is [0, 4), the shape an elasticity has. The largest result either end reaches is 2.5 to the
    // fourth, about 39, so no pair can overflow; the base is above zero, so none asks for one over zero.
    private const long HalfOfOne = 1L << 31;
    private const int BitsOfThePowersBase = 33;
    private const int BitsOfThePowersExponent = 34;

    private readonly int _callsPerFunctionPerTick;

    /// <summary>The scenario's own tick: <see cref="CallsPerFunctionPerTick"/> calls to each function.</summary>
    public DMathLoad()
        : this(CallsPerFunctionPerTick)
    {
    }

    /// <summary>
    /// A tick of <paramref name="callsPerFunctionPerTick"/> calls to each function, for a caller that wants
    /// the loop without the scenario's size: the arguments it draws are the same at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no calls measures nothing.</exception>
    public DMathLoad(int callsPerFunctionPerTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(callsPerFunctionPerTick);

        _callsPerFunctionPerTick = callsPerFunctionPerTick;
    }

    /// <summary>
    /// The raw bits of every result the ticks so far returned, summed as they came and wrapping where the
    /// sum passes a <see cref="long"/>; zero until the first tick. Read after a pass to prove the pass ran:
    /// nothing in the loop can be dropped while its sum leaves the method. It is a count of bits rather than
    /// a <see cref="Fixed64"/> sum because 25,000 exponentials alone reach past the range one holds.
    /// </summary>
    public long Accumulated { get; private set; }

    /// <summary>
    /// Calls each of the four functions the tick's number of times, on arguments from a generator seeded by
    /// <paramref name="tick"/>, summing the raw bits of every result onto <see cref="Accumulated"/>.
    /// </summary>
    public void RunTick(long tick)
    {
        // The tick number seeds the pass's generator, so no two ticks of a pass take the same arguments and a
        // tick that was skipped shows in the sum.
        var state = unchecked((ulong)tick + LoadGenerator.Increment);

        // The property is read and written once a tick, and the size is read once: the calls accumulate in
        // locals, so the loop measures the four functions and not a property or a field.
        var accumulated = Accumulated;
        var calls = _callsPerFunctionPerTick;
        for (var call = 0; call < calls; call++)
        {
            // A step of its own for every argument, each argument taken from the step's high bits: an
            // argument built from a state's low bits would cycle through a handful of values over a tick,
            // the low bits of this generator having periods of 2, 4, 8 and so on.
            state = LoadGenerator.Next(state);
            var root = DMath.Sqrt(Fixed64.FromRaw((long)(state >> 1)));

            // Shifted down by one the state cannot be negative, and the low bit set keeps it off zero: Log
            // accepts every value above zero and no other.
            state = LoadGenerator.Next(state);
            var logarithm = DMath.Log(Fixed64.FromRaw((long)(state >> 1) | 1));

            // Signed, so the exponential is asked for small values as well as large ones.
            state = LoadGenerator.Next(state);
            var exponential = DMath.Exp(Fixed64.FromRaw((long)state >> (64 - BitsOfTheExponentialsArgument)));

            state = LoadGenerator.Next(state);
            var ratio = Fixed64.FromRaw(HalfOfOne + (long)(state >> (64 - BitsOfThePowersBase)));
            state = LoadGenerator.Next(state);
            var elasticity = Fixed64.FromRaw((long)(state >> (64 - BitsOfThePowersExponent)));
            var power = DMath.Pow(ratio, elasticity);

            accumulated = unchecked(accumulated + root.Raw + logarithm.Raw + exponential.Raw + power.Raw);
        }

        Accumulated = accumulated;
    }
}
