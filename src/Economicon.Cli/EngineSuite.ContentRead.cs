// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's second loading scenario, <c>engine:content-read</c>, and the pass it runs. In a file of its
/// own for the reason <c>pack-order</c>'s is: it writes the pack its pass reads, it has something to leave on
/// the disk when the pass is over, and it is a load rather than a tick, so the zero-byte rule says nothing
/// about it (work/m3-content-packs/progress.md, T10).
/// </summary>
public sealed partial class EngineSuite
{
    // content-read's definition: 20,000 defs of four types in one pack, 10 fields and 2 references each,
    // read, bound and validated a tick on one thread (work/m3-defs-binding/goal.md, *Performance*). The tick
    // counts are pack-order's and for its reasons: five warm-up ticks fill caches where there is no
    // compilation tier to climb out of, and an odd count of measured ticks puts the median on the middle tick
    // rather than the lower of two. Twenty-one of them keep a pass of a scenario whose tick is a fraction of
    // a second to a few seconds, where the 101 of the sub-millisecond scenarios would cost far more of every
    // pass of the suite, and a pass is what every A/B comparison runs twice per pair.
    private const int ContentReadWarmUpTicks = 5;
    private const int ContentReadMeasuredTicks = 21;

    // The goal's provisional budget, set without a measurement, is a median of 300 ms for the 20,000 defs
    // (work/m3-defs-binding/goal.md, *Performance*). PLACEHOLDER: the measurement below replaces this.
    private static readonly TickBudget ContentReadBudget = new(
        Median: TimeSpan.FromMilliseconds(300),
        Percentile99: TimeSpan.FromMilliseconds(900),
        Maximum: TimeSpan.FromMilliseconds(900));

    private ContentReadLoad? _contentRead;

    /// <summary>
    /// How many defs the latest pass of <c>content-read</c> bound; none until it has run. A tick binds all
    /// 20,000 or throws, so the count says which ticks really ran: nothing in the loop can be dropped while
    /// it is read here.
    /// </summary>
    public long ContentReadDefsBound => _contentRead?.DefsBound ?? 0;

    // The scenario as the suite hands it over.
    private BenchmarkScenario ContentReadScenario() =>
        new($"{Name}:content-read", ContentReadWarmUpTicks, ContentReadMeasuredTicks, ContentReadBudget,
            StartContentRead)
        {
            // A load and not a tick, as pack-order is: loading runs as a background job and never inside a
            // tick (docs, design section 4.2), so the zero-byte rule says nothing about it and its bytes are
            // reported alone.
            MayAllocate = true,

            // How many defs the pass bound, and whether the pass had to write the pack: the report then says
            // which ticks really ran and whether their time is the load's, in the one line a reader of a
            // loading scenario can check without running a test (ContentReadLoad.Produced).
            Produced = () => _contentRead?.Produced ?? "0 defs bound",
        };

    // A pass of its own for every start, as the suite's other loads have: the start checks the machine's pack
    // is the one the scenario is defined as, and writes it only if it is not, and registers the four def
    // types, so a tick reads, binds and validates and does nothing else. The pack stays on the disk between
    // passes on purpose: one open of a file written seconds ago costs several times one of a file that has
    // been there, and a player's content has been on his disk for weeks (PackOrderLoad).
    private Action<long> StartContentRead(TimeProvider time)
    {
        var load = new ContentReadLoad();
        _contentRead = load;

        return _ => load.RunTick();
    }
}
