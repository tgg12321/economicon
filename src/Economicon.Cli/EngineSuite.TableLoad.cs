// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.ObjectModel;
using Economicon.Core;
using Economicon.DrivenHost;

namespace Economicon.Cli;

/// <summary>
/// The engine suite's <c>table-load</c> scenario: a screen of one table of 10,000 rows by 8 columns, laid out
/// and written to a draw list every frame while a thousand rows' values move, the view scrolls a row and the
/// table is re-sorted by a changing column once a second (goal.md, <c>Performance</c>). It belongs to the
/// engine suite and not to presentation because it opens no GPU device and no window: the frames are the
/// table's own work on the CPU.
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario's full name, which <c>econ bench</c> reports it under.</summary>
    public const string TableLoadName = $"{Name}:table-load";

    private TableLoad? _tableLoad;

    /// <summary>
    /// The same scenario at a size and a budget of the caller's, which is how a test runs the wiring the
    /// full-size pass runs without paying for 10,000 frames.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// No measured frames, or a sort every no frames.
    /// </exception>
    internal BenchmarkScenario TableLoadScenarioOf(
        int warmUpFrames, int measuredFrames, int sortEveryFrames, TickBudget budget) =>
        new(
            TableLoadName,
            warmUpFrames,
            measuredFrames,
            budget,
            time => StartTableLoad(time, warmUpFrames, measuredFrames, sortEveryFrames))
        {
            Produced = () => _tableLoad?.Produced ?? "no pass",

            // The frames and sorts the pass ran, the rows the area shows, the most rows a frame laid out, the
            // cell texts its frames read again, and a sorting frame's cost beside the other frames' (goal.md,
            // *Visibility*). Read once after the pass, so no frame pays for them.
            Counts = () => _tableLoad?.Counts() ?? ReadOnlyDictionary<string, long>.Empty,
            LastTickJson = () => _tableLoad?.LastFrameJson ?? "null",

            // What the source and the view do between frames: a thousand rows' values move and are reported,
            // and the view scrolls a row. Outside the frame the bench times, because what this scenario
            // measures is layout, sorting, cell text and the draw list and not whatever feeds the table; the
            // bytes it allocates are counted all the same, and are none.
            BeforeEachTick = frame => _tableLoad?.BeforeFrame(frame),
        };

    private BenchmarkScenario TableLoadScenario() =>
        TableLoadScenarioOf(
            TableLoadWarmUpFrames, TableLoadMeasuredFrames, TableLoad.SortEveryFrames, TableLoadBudget);

    // A table of its own for every start, as the suite's other cached loads have: the rows a pass moves and
    // the order its sorts leave behind are the pass's own.
    private Action<long> StartTableLoad(
        TimeProvider time, int warmUpFrames, int measuredFrames, int sortEveryFrames)
    {
        var load = new TableLoad(
            time, TableLoadSize.Full, new FixedAdvanceFace(), warmUpFrames, measuredFrames, sortEveryFrames);
        _tableLoad = load;

        return load.RunFrame;
    }
}
