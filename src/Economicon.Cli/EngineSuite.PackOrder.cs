// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's one loading scenario, <c>engine:pack-order</c>, and the pass it runs. In a file of its own
/// because it is the one scenario of the suite that loads rather than ticks: it writes the packs its pass
/// reads, it is the only one with something to remove when the pass is over, and the only one the zero-byte
/// rule says nothing about (work/m3-content-packs/progress.md, T10).
/// </summary>
public sealed partial class EngineSuite
{
    // pack-order's definition: 200 folder packs with three dependencies each, read and ordered a tick
    // (work/m3-content-packs/goal.md, *Performance*). Five warm-up ticks, as the other millisecond scenarios
    // have: the engine compiles a method once and for all on its first call, so there is no tier to climb out
    // of, only caches to fill. An odd count of measured ticks puts the median on the middle tick rather than
    // the lower of two, and 21 of them are a tick of a tenth of a second measured in two seconds: 101, the
    // count the sub-millisecond scenarios use, would cost ten seconds of every pass of the suite, and a pass
    // is what every A/B comparison runs twice per pair and what several tests run in a child process
    // (questions.md, A38). Twenty-one is under the hundred ticks a 99th percentile below the slowest tick
    // needs, so for this scenario the two numbers are the same tick (ScenarioMeasurement.AtPercent).
    private const int PackOrderWarmUpTicks = 5;
    private const int PackOrderMeasuredTicks = 21;

    // The goal's provisional budget, set without a measurement, is a median of 50 ms for the 200 packs
    // (work/m3-content-packs/goal.md, *Performance*). It stays there and the miss is the owner's to answer
    // (questions.md, Q1): on a quiet PC the median measured 39.2 to 45.3 ms before engine:schedule-load
    // joined the same pass and 44.7 to 52.6 ms after it, so it straddles the budget, and a provisional budget
    // may be tightened and never loosened (progress.md, T10).
    //
    // The 99th percentile and the maximum, which the goal did not name, are set from that measurement: the
    // same tick over 21 measured ticks, so both are 2.3x the slowest tick of those runs, rounded. The slowest
    // of 21 loads is Windows taking the disk away rather than the work growing, which is the reasoning
    // entity-ids' maximum uses for the operating system taking a core; and the maximum is also what counts a
    // hitch, so one the owner's own game trips would report hitches that are nothing of the sort.
    private static readonly TickBudget PackOrderBudget = new(
        Median: TimeSpan.FromMilliseconds(50),
        Percentile99: TimeSpan.FromMilliseconds(300),
        Maximum: TimeSpan.FromMilliseconds(300));

    private PackOrderLoad? _packOrder;

    /// <summary>
    /// How many packs the latest pass of <c>pack-order</c> put in load order; none until it has run. A tick
    /// orders all 200 packs or throws, so the count says which ticks really ran: nothing in the loop can be
    /// dropped while it is read here.
    /// </summary>
    public long PackOrderPacksOrdered => _packOrder?.PacksOrdered ?? 0;

    // The scenario as the suite hands it over.
    private BenchmarkScenario PackOrderScenario() =>
        new($"{Name}:pack-order", PackOrderWarmUpTicks, PackOrderMeasuredTicks, PackOrderBudget, StartPackOrder)
        {
            // The one scenario of the suite that loads rather than ticks: loading runs as a background job
            // and never inside a tick (docs, design section 4.2), so the zero-byte rule says nothing about
            // it and its bytes are reported alone (work/m3-content-packs/progress.md, T10).
            MayAllocate = true,

            // How many packs the pass put in load order: the report then says which ticks really ran, in the
            // one number a reader of a loading scenario can check without running a test.
            Produced = () => FormattableString.Invariant($"{PackOrderPacksOrdered} packs ordered"),
        };

    // A pass of its own for every start, as the suite's tick scenarios have: the start writes the pass's
    // 200 packs, so a tick reads and orders and does nothing else. The packs of the pass before it go with
    // it, as diag-load's sampler does: a pass's folder may not outlive its pass.
    private Action<long> StartPackOrder(TimeProvider time)
    {
        var load = new PackOrderLoad();
        _packOrder?.Dispose();
        _packOrder = load;

        return _ => load.RunTick();
    }
}
