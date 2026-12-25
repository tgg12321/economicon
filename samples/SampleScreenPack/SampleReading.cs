// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace SampleScreenPack;

/// <summary>
/// The synthetic value the sample screen's data is made of: a reading in fixed point that each numbered thing
/// starts somewhere of its own and carries one step of a cycle further every tick. Shared by the lines the
/// screen's list shows and the entries its table shows, so both move the same way.
/// </summary>
internal static class SampleReading
{
    // One whole unit as Fixed64 holds it (Q32.32). Readings are built from raw counts so a reading is exact
    // arithmetic on integers and never a measurement that could differ between machines.
    private const long WholeRaw = 1L << 32;

    /// <summary>
    /// How many ticks a reading takes to run its range and come back to where it started. A power of two, so
    /// the range divides into it exactly and a tick's step is a whole raw count with nothing rounded away.
    /// </summary>
    internal const long CycleTicks = 64;

    /// <summary>The whole units a reading runs through: every published value stays inside this range.</summary>
    internal const int RangeWhole = 100;

    /// <summary>
    /// What the thing numbered <paramref name="number"/> reads on <paramref name="tick"/>: its own number
    /// sets where it starts, and the tick carries it one step of the cycle further, wrapping at the range.
    /// The tick is reduced modulo the cycle before the multiply, so the product stays small however long a
    /// world runs. A reading is a function of the tick and the number, not a running sum, so a view that
    /// joins the run late reads the same values as one that watched from the start.
    /// </summary>
    internal static Fixed64 At(long tick, long number)
    {
        var range = RangeWhole * WholeRaw;
        var started = number % RangeWhole * WholeRaw;
        return Fixed64.FromRaw((started + (tick % CycleTicks * (range / CycleTicks))) % range);
    }

    /// <summary>
    /// A reading as a share of the whole range, which is a ratio between zero and one: what the table's
    /// fourth column holds, so a column of ratios sits beside a column of readings.
    /// </summary>
    internal static Fixed64 ShareOf(Fixed64 reading) => Fixed64.FromRaw(reading.Raw / RangeWhole);
}
