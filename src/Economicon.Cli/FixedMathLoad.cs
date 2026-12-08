// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The <c>fixed-math</c> scenario: a tick that does nothing but 1,000,000 overflow-checked
/// <see cref="Fixed64"/> multiply-and-adds. It reaches the type only through Economicon.Core's public API, as
/// a mod does. Public so the tests and the suite can run it, as <see cref="DiagLoad"/> is.
/// </summary>
public sealed class FixedMathLoad
{
    /// <summary>The multiply-and-adds one tick does (work/m1-fixed-math/goal.md, <c>Performance</c>).</summary>
    public const int ProductsPerTick = 1_000_000;

    // Knuth's MMIX constants for a 64-bit linear congruential generator. The operands are generated in the
    // loop rather than read from an array, so a tick measures the arithmetic and not memory: a million pairs
    // in an array would be 16 MB of cache misses on top of the products (work/m1-fixed-math/progress.md, T1).
    private const ulong Multiplier = 6364136223846793005;
    private const ulong Increment = 1442695040888963407;

    /// <summary>
    /// The sum of every product the ticks so far accumulated; zero until the first tick. Read after a pass to
    /// prove the pass ran: nothing in the loop can be dropped while its sum leaves the method.
    /// </summary>
    public Fixed64 Accumulated { get; private set; }

    /// <summary>
    /// Multiplies and adds a million pairs, each pair from one step of the generator seeded by
    /// <paramref name="tick"/>, onto <see cref="Accumulated"/>.
    /// </summary>
    /// <exception cref="OverflowException">
    /// A product or the running sum is outside the range a <see cref="Fixed64"/> holds. The operands below
    /// keep both far inside it, so this is the scenario breaking rather than a case it measures.
    /// </exception>
    public void RunTick(long tick)
    {
        // The tick number seeds the pass's generator, so no two ticks of a pass multiply the same pairs and a
        // tick that was skipped shows in the sum.
        var previous = unchecked((ulong)tick + Increment);
        var state = unchecked((previous * Multiplier) + Increment);

        // The property is read and written once a tick: a million products accumulate in a local, so the
        // loop measures the arithmetic and not a property.
        var accumulated = Accumulated;
        for (var product = 0; product < ProductsPerTick; product++)
        {
            // The top 40 bits of this step, signed, times the top 32 of the step before, unsigned: a left in
            // [-128, 128) and a right in [0, 1), the shape a price times a rate has. The true product is
            // wider than 64 bits on all but a handful of iterations, so the tick pays for the 128-bit
            // intermediate the multiply always takes, and the discarded 32 bits are unbiased, so the
            // rounding carry is mispredicted about half the time, as it would be in real use
            // (work/m1-fixed-math/progress.md, T1).
            //
            // Two slices of one step would not do: the right would be the left's own high bits, which makes
            // every product of a negative left a large one and drifts the sum by about -2⁵⁵ a tick, past the
            // range within a pass. The step before costs nothing - it is in a register already - while a
            // second step a step waits for, or a second stream beside it, is a chain of 64-bit multiplies
            // that ends up costing more than the products do (T6).
            state = unchecked((state * Multiplier) + Increment);
            accumulated += Fixed64.FromRaw((long)state >> 24) * Fixed64.FromRaw((long)(previous >> 32));
            previous = state;
        }

        Accumulated = accumulated;
    }
}
