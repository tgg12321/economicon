// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace TestMod;

/// <summary>
/// The stand-in mod's own section of the hash trail, <c>testmod:widgets</c>: what the mod's own use of the
/// engine's exact numbers comes to for a fixed list of batch sizes, so a mod's results are compared between
/// Windows, Linux, macOS and the native build the way the engine's are. Declared through
/// <see cref="HashTrailSection"/>, the declaration the engine's own sections use, and handed to
/// <c>econ hash-trail</c> in-process until the mod loader exists (M6).
/// </summary>
public static class WidgetTrail
{
    /// <summary>
    /// The batch sizes the section prices: both ends of the ring <see cref="WidgetPricing"/> runs over, a
    /// size whose square root is exact and several whose root is not, so a rounding step that moved on one
    /// machine shows in a line of its own. A span property and not a static array, because a tier L
    /// assembly may hold no static whose elements can be changed through it (<c>ECON0102</c>), and not the
    /// immutable array the engine's own fixed tables use, because that type's assembly is a reference a mod
    /// of this engine must not carry. The span hands out a fresh array on each read, which costs nothing
    /// here: it is read when the trail is written, never in a tick.
    /// </summary>
    private static ReadOnlySpan<long> Batches => [1, 2, 3, 7, 16, 100, 1_000, 1_024];

    /// <summary>The mod's section; nothing is written until the trail is.</summary>
    public static HashTrailSection Section() => new("testmod:widgets", WriteTo);

    // Two rows, each over the same batch sizes: the price of one widget in the batch, and the money the batch
    // earns. A rounding rule that changed would move the money row and leave the price row where it was.
    private static void WriteTo(HashTrail trail)
    {
        foreach (var widgets in Batches)
        {
            trail.Line("price", Hex(widgets), "ok", Hex(WidgetPricing.PriceOf(widgets).Raw));
        }

        var pricing = new WidgetPricing();
        foreach (var widgets in Batches)
        {
            trail.Line("money", Hex(widgets), "ok", pricing.Sell(widgets).ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>A raw 64-bit value as the 16 hex digits every machine writes for it.</summary>
    private static string Hex(long value) =>
        ((ulong)value).ToString("x16", CultureInfo.InvariantCulture);
}
