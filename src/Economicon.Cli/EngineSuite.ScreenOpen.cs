// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.ObjectModel;
using Economicon.Core;
using Economicon.DrivenHost;

namespace Economicon.Cli;

/// <summary>
/// The engine suite's <c>screen-open-under-load</c> scenario: a screen of 5,000 widgets read from a pack's
/// layout file on a thread of its own and opened while the frames of <c>table-load</c> keep running
/// (work/m5-layout-files/goal.md, <c>Performance</c>). It belongs to the engine suite and not to presentation
/// for the same reason table-load does: it opens no GPU device and no window, so its frames are the layout,
/// the text and the draw list of the screen on the CPU.
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario's full name, which <c>econ bench</c> reports it under.</summary>
    public const string ScreenOpenName = $"{Name}:screen-open-under-load";

    private ScreenOpenUnderLoad? _screenOpen;

    /// <summary>
    /// The same scenario at a size, a pack folder and a budget of the caller's, which is how a test runs the
    /// wiring the full-size pass runs without reading 5,000 widgets into the machine's own fixture.
    /// </summary>
    internal BenchmarkScenario ScreenOpenScenarioOf(
        int widgets,
        TableLoadSize size,
        int warmUpFrames,
        int measuredFrames,
        int sortEveryFrames,
        TickBudget budget,
        string folder) =>
        new(
            ScreenOpenName,
            warmUpFrames,
            measuredFrames,
            budget,
            time => StartScreenOpen(
                time, widgets, size, warmUpFrames, measuredFrames, sortEveryFrames, folder))
        {
            // The frame that builds the screen allocates it - the widget state of 5,000 widgets and the tree's
            // own arrays - and the reading thread allocates the defs it parses. Every frame after it allocates
            // nothing, which the engine's own allocation test proves (ScreenBindingAllocationTests).
            MayAllocate = true,
            Produced = () => _screenOpen?.Produced ?? "no pass",

            // What the opening cost, what the reading took beside the frames, the widgets built and the
            // frames of each sort, beside the table load's own counts (goal.md, *Visibility*).
            Counts = () => _screenOpen?.Counts() ?? ReadOnlyDictionary<string, long>.Empty,
            LastTickJson = () => _screenOpen?.LastFrameJson ?? "null",
            Faults = () => _screenOpen?.Faults() ?? [],

            // What the table load underneath does between frames and is not measured as part of one.
            BeforeEachTick = frame => _screenOpen?.BeforeFrame(frame),
        };

    private BenchmarkScenario ScreenOpenScenario() =>
        ScreenOpenScenarioOf(
            ScreenOpenUnderLoad.Widgets,
            TableLoadSize.Full,
            ScreenOpenWarmUpFrames,
            ScreenOpenMeasuredFrames,
            TableLoad.SortEveryFrames,
            ScreenOpenBudget,
            ScreenOpenUnderLoad.Folder);

    // The scene's reading thread is told to stop and joined, as the suite's other scenes with a thread of
    // their own are (Dispose).
    private void DisposeScreenOpen() => _screenOpen?.Dispose();

    // A scene of its own for every start, as the suite's other cached loads have: the screen a pass opened
    // and the frames it drew are the pass's own.
    private Action<long> StartScreenOpen(
        TimeProvider time,
        int widgets,
        TableLoadSize size,
        int warmUpFrames,
        int measuredFrames,
        int sortEveryFrames,
        string folder)
    {
        _screenOpen?.Dispose();
        var scene = new ScreenOpenUnderLoad(
            time, widgets, size, new FixedAdvanceFace(), warmUpFrames, measuredFrames, sortEveryFrames, folder);
        _screenOpen = scene;

        return scene.RunFrame;
    }
}
