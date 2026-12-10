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
    // read, bound and validated a tick on one thread (work/m3-defs-binding/goal.md, *Performance*). Five
    // warm-up ticks, as pack-order has: the engine compiles a method once and for all on its first call, so
    // there is no tier to climb out of, only caches to fill. An odd count of measured ticks puts the median
    // on the middle tick rather than the lower of two.
    //
    // Eleven of them, where every other scenario of the suite has 21 or 101: this scenario's tick is the
    // most expensive in the suite by five times, so 16 ticks are 4.5 s of every pass where 26 were 7.4 s
    // and 101 would be half a minute. A pass is what a test runs in a child process and what every A/B
    // comparison runs twice per pair, and on a hosted macOS runner - several times slower again - 26 ticks
    // of it took the whole pass past the two minutes a pass was allowed (progress.md, T9). The 99th
    // percentile and the maximum are the same tick at either count, so nothing is lost there; the median is
    // the 6th of 11 ticks rather than the 11th of 21.
    private const int ContentReadWarmUpTicks = 5;
    private const int ContentReadMeasuredTicks = 11;

    // The goal's provisional median of 300 ms for the 20,000 defs (work/m3-defs-binding/goal.md,
    // *Performance*), which stands: T10 brought the read under it and T9 recorded the baseline measured on the
    // owner's PC (median 212.3 ms). The 99th percentile and the maximum are still the provisional 900 ms
    // against a measured 226 ms, so a threefold regression in the tail would pass; tightening them wants the
    // tail measured on a busy PC first (progress.md, adversary round 1, follow-ups).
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
