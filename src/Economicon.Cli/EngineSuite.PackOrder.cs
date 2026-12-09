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
    // (work/m3-content-packs/goal.md, *Performance*). It stays there, and after T11 and T12 took the second
    // open of every pack and the chunk buffer per read out of the load it holds: over 22 passes measured on
    // a quiet PC the median is 22.0 to 26.6 ms in twenty of them and 33.5 and 34.0 ms in the other two
    // (progress.md, T10). The convention the other scenarios' budgets use - 1.9x the slowest median
    // measured, as m1-fixed-math and m1-rng-ids took theirs - would put it at 65 ms, which is looser than
    // the goal's own number, so 50 ms is the tighter of the two and the one that stands. A budget may be
    // tightened and never loosened (goal.md, *Performance*).
    //
    // The 99th percentile and the maximum, which the goal did not name, are set from that measurement by the
    // same rule as before: the same tick over 21 measured ticks, so both are 2.3x the slowest tick of those
    // passes (64.4 ms), rounded. They were 300 ms when that slowest tick was 132 ms, before the allocation
    // went; the measurement halved, so the number does too. The slowest of 21 loads is Windows taking the
    // disk away rather than the work growing - the 64.4 ms tick sat in a pass whose median was 26.0 ms and
    // whose witness scenario was within its own tolerance - which is the reasoning entity-ids' maximum uses
    // for the operating system taking a core; and the maximum is also what counts a hitch, so one the owner's
    // own game trips would report hitches that are nothing of the sort. That is why the tail keeps 2.3x where
    // the median keeps 1.9x.
    private static readonly TickBudget PackOrderBudget = new(
        Median: TimeSpan.FromMilliseconds(50),
        Percentile99: TimeSpan.FromMilliseconds(150),
        Maximum: TimeSpan.FromMilliseconds(150));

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

            // How many packs the pass put in load order, and whether the pass had to write them: the report
            // then says which ticks really ran and whether their time is the load's, in the one line a
            // reader of a loading scenario can check without running a test (PackOrderLoad.Produced).
            Produced = () => _packOrder?.Produced ?? "0 packs ordered",
        };

    // A pass of its own for every start, as the suite's tick scenarios have: the start checks the machine's
    // 200 packs are the ones the scenario is defined as, and writes them only if they are not, so a tick
    // reads and orders and does nothing else. The packs stay on the disk between passes on purpose: one open
    // of a file written seconds ago costs five times one of a file that has been there, and a player's mods
    // have been on his disk for weeks (progress.md, T13; questions.md, Q2).
    private Action<long> StartPackOrder(TimeProvider time)
    {
        var load = new PackOrderLoad();
        _packOrder = load;

        return _ => load.RunTick();
    }
}
