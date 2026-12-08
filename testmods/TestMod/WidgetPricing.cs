// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace TestMod;

/// <summary>
/// What the stand-in mod does with the engine's exact numbers: it prices a batch of widgets as a
/// <see cref="Fixed64"/> and turns that into money in minor units, reaching <see cref="Fixed64"/>,
/// <see cref="DMath"/> and the money helpers through Economicon.Core's public API alone. A mod's own tick
/// (<see cref="Workshop"/>) and a mod's own benchmark scenario (<see cref="PricingBenchmark"/>) both price
/// through here.
/// </summary>
/// <remarks>
/// Test data for a stand-in mod, not a price or a curve anyone approved: no number here is one a game or a
/// mod would tune (work/m1-fixed-math/goal.md, <c>Moddability</c>).
/// </remarks>
public sealed class WidgetPricing
{
    // The batches one tick of RunTick prices: enough that a tick is a tenth of a frame at 144 fps, so what
    // the mod's arithmetic costs is a number a report can hold apart from the noise of a short tick.
    private const int BatchesPerTick = 10_000;

    // The batch sizes a tick runs over, as a ring of 1,024: wide enough that the root of a batch is a
    // different root nearly every time, and small enough that the sizes stay in cache.
    private const long RingOfBatchSizes = 1_024;
    private const long RingMask = RingOfBatchSizes - 1;

    // 12.50 minor units a widget in a batch of one, exact in Q32.32: twenty-five halved rather than written
    // as raw bits, so the price reads as the price it is. Fixed64 takes no fraction from text or from a
    // double, which is the point - a mod builds one from whole numbers and the exact operations.
    private static readonly Fixed64 UnitPrice = (Fixed64)25 / 2;

    /// <summary>
    /// The money every batch priced so far earned, in minor units; nothing until the first batch. Read after a
    /// pass to prove the pass ran: nothing in the loop can be dropped while its total leaves the method.
    /// </summary>
    public long Earned { get; private set; }

    /// <summary>
    /// What one widget costs in a batch of <paramref name="widgets"/> of them, in minor units: the unit price
    /// times the square root of the batch.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The price is outside the range a <see cref="Fixed64"/> holds, which the batch sizes below keep it far
    /// inside.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="widgets"/> is negative.</exception>
    public static Fixed64 PriceOf(long widgets) => UnitPrice * DMath.Sqrt((Fixed64)widgets);

    /// <summary>
    /// Prices one batch of <paramref name="widgets"/> widgets, adds what it earned to <see cref="Earned"/> and
    /// returns it, in minor units, rounded to the nearest and an exact half to the even unit.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The money this batch earned, or the total with it, is outside the range a <see cref="long"/> holds.
    /// </exception>
    public long Sell(long widgets)
    {
        var money = DMath.Scale(widgets, PriceOf(widgets));
        Earned = DMath.Add(Earned, money);

        return money;
    }

    /// <summary>
    /// Prices its batches, their sizes running up the ring from the one
    /// <paramref name="tick"/> starts at, so no two ticks of a pass price the same batches and a tick that was
    /// skipped shows in <see cref="Earned"/>.
    /// </summary>
    public void RunTick(long tick)
    {
        var widgets = (tick & RingMask) + 1;
        for (var batch = 0; batch < BatchesPerTick; batch++)
        {
            Sell(widgets);
            widgets = (widgets & RingMask) + 1;
        }
    }
}
