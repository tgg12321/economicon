// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

// The sizes and budgets of the scenes whose tick is a frame of a screen laid out and drawn on the CPU, in the
// order a pass runs them. Apart from EngineSuite.Budgets.cs, which holds the rest, so neither file outgrows
// the length the guard scan allows.
public sealed partial class EngineSuite
{
    // table-load's definition: one table of 10,000 rows by 8 columns of text, whole numbers and fixed-point
    // values in a 2,560 by 1,440 area (work/m5-table-spike/goal.md, *Performance*; the shape in TableLoad).
    // The 10,000 measured frames the goal asks for, after two sorts' worth of warm-up, so the first measured
    // frame finds a table that has been laid out, sorted and drawn before. A sort lands in 69 measured
    // frames, which is enough of them to have a median of their own.
    private const int TableLoadWarmUpFrames = 2 * TableLoad.SortEveryFrames;
    private const int TableLoadMeasuredFrames = 10_000;

    // The table's budget. goal.md's provisional median is 1 ms; seven Release passes on the owner's PC, four
    // of them four at a time, measured medians of 6.6 to 6.7 us, 99th percentiles of 71.9 to 124.9 us and
    // slowest frames of 0.770 to 1.503 ms, every one of them a frame that sorted
    // (work/m5-table-spike/progress.md, T7). The median is tightened to 50 us, which is 7.5x the slowest
    // median measured: the median held to a tenth of a microsecond across every pass, but a frame of
    // microseconds shares its cores with the owner's game, and the baseline comparison is what catches a
    // regression finer than that. The 99th percentile is 2.4x the worst measured and the maximum 2x the
    // slowest frame, both of which vary by half a pass to a pass. The maximum stays well under design
    // section 9's 6.9 ms frame, so a sort that would eat a frame fails the pass instead of passing it. A
    // provisional budget may be tightened and never loosened (goal.md, *Performance*).
    private static readonly TickBudget TableLoadBudget = new(
        Median: TimeSpan.FromMicroseconds(50),
        Percentile99: TimeSpan.FromMicroseconds(300),
        Maximum: TimeSpan.FromMilliseconds(3));

    // screen-open-under-load's definition: the 5,000-widget screen of a pack's layout file opened while
    // table-load runs at its own size (work/m5-layout-files/goal.md, *Performance*; the shape in
    // ScreenOpenUnderLoad). The scene paces its frames to 144 a second, as a game runs them, so the warm-up is
    // two seconds and the measured frames five: the screen is asked for on the first measured frame, the
    // reading and checking of 5,000 widget defs take a few tens of frames, and the hundreds after them are
    // frames of the open screen. The warm-up is twice table-load's own, which puts two of its sorts in it.
    private const int ScreenOpenWarmUpFrames = 288;
    private const int ScreenOpenMeasuredFrames = 720;

    // The scene's budget: no frame over 13.9 ms, twice design section 9's frame at 144 fps, which is the only
    // figure goal.md's table gives it. No median or 99th percentile, as art-load has none: what the goal asks
    // of this scene is that no frame hitches while a screen opens and that the screen is there within 250 ms
    // of the request (ScreenOpenUnderLoad.OpenLimit, checked in the scene's own faults), not what a typical
    // frame of it costs. The maximum is design's own figure and was never provisional; the first measurement
    // of the median and the 99th percentile is the owner's (work/m5-layout-files/plan.json, T10).
    private static readonly TickBudget ScreenOpenBudget = new(
        Median: TimeSpan.MaxValue,
        Percentile99: TimeSpan.MaxValue,
        Maximum: TimeSpan.FromMilliseconds(13.9));
}
