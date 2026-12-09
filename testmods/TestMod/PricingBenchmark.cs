// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace TestMod;

/// <summary>
/// The stand-in mod's second benchmark scenario, <c>testmod:pricing</c>: a tick that prices and sells ten
/// thousand batches of widgets, so what the mod's use of <see cref="Fixed64"/>, <see cref="DMath"/> and the
/// money helpers costs has a number of its own, apart from the zone, the metrics and the log line
/// <c>testmod:workshop</c> times. Named and budgeted through Economicon.Core's public API alone, as a mod
/// declares its own, and handed to <c>econ bench</c> in-process until the mod loader exists (M6).
/// It keeps what the latest pass made, so nothing a pass made outlives it.
/// </summary>
public sealed class PricingBenchmark
{
    // The size of one pass. The tick counts are the engine scenarios' and for their reasons: an odd count of
    // measured ticks puts the median on the middle tick rather than the lower of two, 101 is the first odd
    // count whose 99th percentile is not the slowest tick, and five warm-up ticks fill caches where there is
    // no compilation tier to climb out of (EngineSuite).
    private const int WarmUpTicks = 5;
    private const int MeasuredTicks = 101;

    // Test data for a stand-in mod, not a budget anyone approved. Eight Release runs on the owner's PC, four
    // of them four at a time, measured medians of 0.552 to 0.575 ms, 99th percentiles to 0.702 ms and a
    // slowest tick of 0.811 ms (work/m1-fixed-math/progress.md, T18). The median and the 99th percentile sit
    // well above the worst of those, so a loaded machine never fails this for the machine's sake, and the
    // slowest tick is held to one frame at 144 fps, which is what any tick must keep (docs/design, section 9).
    // That frame is 6.9 ms, written as whole milliseconds and microseconds: the overload that takes one
    // number takes a double, which tier L code must not hold (ECON0100), and 6 ms 900 us is the same length
    // exactly.
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(3),
        Maximum: TimeSpan.FromMilliseconds(6, 900));

    private WidgetPricing? _pricing;

    /// <summary>
    /// The money the latest pass earned, in minor units; nothing until it has run. A tick's ten thousand
    /// priced batches are the pass's whole work, so the total says which ticks really ran: nothing in the loop
    /// can be dropped while its money is read here.
    /// </summary>
    public long Earned => _pricing?.Earned ?? 0;

    /// <summary>The mod's scenario; nothing runs until <c>econ bench</c> starts it.</summary>
    public BenchmarkScenario Scenario() => new("testmod:pricing", WarmUpTicks, MeasuredTicks, Budget, Start)
    {
        // What the pass earned, in minor units: the report then says which ticks really ran
        // (work/m1-fixed-math/questions.md, A31).
        Produced = () => Earned.ToString(CultureInfo.InvariantCulture),
    };

    // A pass of its own for every start, as the engine's scenarios have: the money read after a pass is that
    // pass's alone. The loop reads no clock, so the host's is not passed on.
    private Action<long> Start(TimeProvider time)
    {
        var pricing = new WidgetPricing();
        _pricing = pricing;

        return pricing.RunTick;
    }
}
