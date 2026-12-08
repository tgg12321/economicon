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

    // The generator both engine loads draw from (LoadGenerator). A million pairs in an array would be 16 MB
    // of cache misses on top of the products (work/m1-fixed-math/progress.md, T1). Stepped inline below
    // rather than through LoadGenerator.Next: this loop's shape is the one T6 measured.
    private const ulong Multiplier = LoadGenerator.Multiplier;
    private const ulong Increment = LoadGenerator.Increment;

    private readonly int _productsPerTick;

    /// <summary>The scenario's own tick: <see cref="ProductsPerTick"/> products.</summary>
    public FixedMathLoad()
        : this(ProductsPerTick)
    {
    }

    /// <summary>
    /// A tick of <paramref name="productsPerTick"/> products, for a caller that wants the loop without the
    /// scenario's size: the pairs it draws and the rounding each product takes are the same at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no products measures nothing.</exception>
    public FixedMathLoad(int productsPerTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(productsPerTick);

        _productsPerTick = productsPerTick;
    }

    /// <summary>
    /// The sum of every product the ticks so far accumulated; zero until the first tick. Read after a pass to
    /// prove the pass ran: nothing in the loop can be dropped while its sum leaves the method.
    /// </summary>
    public Fixed64 Accumulated { get; private set; }

    /// <summary>
    /// Multiplies and adds the tick's pairs, each pair from one step of the generator seeded by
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

        // The property is read and written once a tick, and the size is read once: a million products
        // accumulate in locals, so the loop measures the arithmetic and not a property or a field.
        var accumulated = Accumulated;
        var products = _productsPerTick;
        for (var product = 0; product < products; product++)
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
