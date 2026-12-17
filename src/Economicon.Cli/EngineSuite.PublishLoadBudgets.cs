// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

// The size and the budgets of the publication pair. Apart from EngineSuite.Budgets.cs and
// EngineSuite.CoreLoadBudgets.cs, which hold the rest of the suite's, so no file outgrows the length the
// guard scan allows.
public sealed partial class EngineSuite
{
    // publish-load's definition: the shape the goal's *Performance* table names - 100,000 entities in four
    // archetypes, a place of two Fixed64 values on each, 1,000 removals and 1,000 spawns a tick, and the
    // places published with the tick before's beside them (work/m4-publication/goal.md, *Performance*). Its
    // churn is a thousand of a hundred thousand a tick, core-load's ratio, so the warm-up is that
    // scenario's 300 ticks: three turnovers of the churn, where the free list and the tables reach the shape
    // a long run holds them in. An odd count of measured ticks puts the median on the middle tick rather
    // than the lower of two.
    private const int PublishLoadWarmUpTicks = 300;
    private const int PublishLoadMeasuredTicks = 1_001;

    // The metric samples each pass's world holds: its measured ticks, so the ring holds exactly those once
    // the fill and the warm-up have rolled through it, and what the report says about the copy is of the
    // same ticks as what it says about the tick (EngineSuite.PublishLoad.cs).
    private const int PublishLoadSampleCapacity = PublishLoadMeasuredTicks;

    // What the copy of the subscribed publications may cost at this size: one millisecond on the median. It
    // is read as what the watched pass's median adds over the unwatched one's, because the budget is about
    // the Publish copy and not about the whole tick: the two passes are the same world over the same ticks
    // and differ in the subscription and the reader thread alone, so the difference is the copy and the
    // hand-over and nothing else. Both medians are measured in one pass on one machine, so the allowance
    // holds or fails whatever the machine's speed, as command-load's does. The 99th percentile is reported
    // and judged by nothing: the goal states a median.
    //
    // The epic's provisional 0.5 ms was never measured on this machine and the copy has never been within
    // it here: the owner re-set the allowance from the measured cost in his answer to Q3
    // (work/m2-tooling-acceptance/questions.md), the one case where a provisional budget is loosened rather
    // than tightened (goal.md, *Performance*).
    private static readonly TimeSpan PublishLoadCopyMayTake = TimeSpan.FromMilliseconds(1);

    private static readonly AddedCostLimit WithinAMillisecondOfTheUnwatchedWorld =
        new(PublishLoadNoViewName, PublishLoadCopyMayTake);

    // Each pass's own three times: the same three core-load's budget states, which is the epic's ceiling for
    // a tick of a world of this size on the owner's PC - a median of 4 ms, a 99th percentile of 6.9 ms (the
    // whole frame at 144 fps) and a slowest tick of 13.9 ms, two frames and the most any frame may cost
    // during play (docs/design, section 9). The goal sets no budget on publish-load's whole tick, so the one
    // for a world of the same entity count stands for it: nothing this scenario's lighter tick does may cost
    // more than core-load's full one. The copy itself is held to the allowance above. Written out rather
    // than read off CoreLoadBudget, which the build cannot know is initialized first. A budget may be
    // tightened and never loosened.
    private static readonly TickBudget PublishLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(4),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));
}
