// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Cli;

/// <summary>
/// The suite's three diagnostics variants, each advancing eight full-size <c>core-load</c> worlds on one
/// shared pool of eight threads: one that makes no zone, metric or log call, one that makes them with the
/// zone capture off and one with it on. Each of the latter two says what its tick costs over the first, which
/// is the measurement the diagnostics budget is proposed from (work/m1-jobs/goal.md, *Done when*,
/// "Diagnostics budget measured and proposed"). In a file of their own, as the parallel scenarios are
/// (EngineSuite.JobsLoad.cs).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>
    /// The threads of the pool every <c>core-load</c> scenario of the suite runs on: the one world and the
    /// eight share it (goal.md, *Performance*, the eight worker threads <c>core-load</c> is measured on;
    /// work/m1-jobs/goal.md, *Done when*, "one shared pool of 8 threads").
    /// </summary>
    public const int CoreLoadThreads = 8;

    /// <summary>The scenario that makes no zone, metric or log call: what the other two are read against.</summary>
    public const string CoreLoadWorldsWithNoDiagnostics = $"{Name}:core-load-8-worlds-no-diagnostics";

    /// <summary>The scenario that makes every diagnostics call with the zone capture off.</summary>
    public const string CoreLoadWorldsWithCaptureOff = $"{Name}:core-load-8-worlds-capture-off";

    /// <summary>The scenario that makes every diagnostics call with the zone capture on.</summary>
    public const string CoreLoadWorldsWithCaptureOn = $"{Name}:core-load-8-worlds-capture-on";

    // The report's names for what each variant's worlds really did, which is what says a variant made the
    // calls it is named for.
    private const string ZonesClosedCountName = "zonesClosed";
    private const string LogLinesWrittenCountName = "logLinesWritten";
    private const string LogLinesDroppedCountName = "logLinesDropped";
    private const string MetricSeriesCountName = "metricSeries";

    // A tick of this shape is eight worlds of 100,000 entities each, tens of milliseconds of work, so the
    // tick counts are pack-order's and for its reasons: an odd count of measured ticks puts the median on the
    // middle tick, and 21 of a tick that costs tens of milliseconds are a second of a pass where 101 would be
    // five. Five warm-up ticks fill caches where there is no compilation tier to climb out of
    // (TieredCompilation is off), and the worlds are filled in the pass's own start, before the warm-up.
    private const int CoreLoadWorldsWarmUpTicks = 5;
    private const int CoreLoadWorldsMeasuredTicks = 21;

    // The pool the one world and all three variants' worlds share: one pool of eight threads for the whole
    // suite, so a pass makes its workers once (goal.md, *Done when*, "one shared pool of 8 threads"). Its
    // workers end with the suite.
    private readonly JobScheduler _coreLoadJobs = new(CoreLoadThreads);

    private CoreLoadWorlds? _withNoDiagnostics;
    private CoreLoadWorlds? _withCaptureOff;
    private CoreLoadWorlds? _withCaptureOn;

    // The variant with no diagnostics first: the other two report what they cost over the median, 99th
    // percentile and maximum it measured in the same pass.
    private BenchmarkScenario[] CoreLoadWorldsVariants() =>
    [
        Variant(CoreLoadWorldsWithNoDiagnostics, StartWithNoDiagnostics, () => _withNoDiagnostics),
        Variant(
            CoreLoadWorldsWithCaptureOff, StartWithCaptureOff, () => _withCaptureOff,
            AFifthOfTheNoDiagnosticsMedian),
        Variant(
            CoreLoadWorldsWithCaptureOn, StartWithCaptureOn, () => _withCaptureOn,
            AFifthOfTheNoDiagnosticsMedian),
    ];

    // One variant. It has no tick budget: the owner set none for this row, and what he set from these
    // numbers instead is an allowance on what the diagnostics add (goal.md, *Performance*, the diagnostics
    // row, 2026-12-06; questions.md, Q1). The report carries the pool it ran on, what each system of the
    // eight worlds cost the process's tick, the eight worlds' folded state hash, which every variant leaves
    // at the same number, and what its worlds' diagnostics did.
    private static BenchmarkScenario Variant(
        string name, Func<TimeProvider, Action<long>> start, Func<CoreLoadWorlds?> latestPass,
        AddedCostLimit? addedCostLimit = null) =>
        new(name, CoreLoadWorldsWarmUpTicks, CoreLoadWorldsMeasuredTicks, NoTickBudget, start)
        {
            ParallelWork = CoreLoadWorldsWork,
            AddedCostLimit = addedCostLimit,
            Systems = () => latestPass()?.SystemTimes() ?? [],
            StateHashes = () => StateHashesOf(latestPass()),
            Counts = () => WhatItsDiagnosticsDid(latestPass()),
        };

    // What a variant's latest pass left its eight worlds at, which every scenario that runs a world says
    // (work/m1-table-stores-hashing/goal.md, *Done when*, item 6). A report reads it after a pass; before one
    // there are no worlds, as there is no world for the suite's one-world scenarios.
    private static ScenarioStateHashes StateHashesOf(CoreLoadWorlds? latestPass) =>
        (latestPass ?? throw new InvalidOperationException(
            "The scenario has not run, so its worlds have no hashes.")).StateHashes();

    // The three variants' worlds are built on the numbers the host names, which is what every world the
    // engine's own scenarios build runs on (progress.md, T4). The variant that reads its settings out of a
    // loaded database is the fourth (EngineSuite.CoreLoadWorldsFromContent.cs).
    private Action<long> StartWithNoDiagnostics(TimeProvider time) =>
        ANewPassOf(
            ref _withNoDiagnostics, time, withDiagnostics: false, capturing: false, DefDatabase.None());

    private Action<long> StartWithCaptureOff(TimeProvider time) =>
        ANewPassOf(ref _withCaptureOff, time, withDiagnostics: true, capturing: false, DefDatabase.None());

    private Action<long> StartWithCaptureOn(TimeProvider time) =>
        ANewPassOf(ref _withCaptureOn, time, withDiagnostics: true, capturing: true, DefDatabase.None());

    // A pass of its own for every start, as the scenarios of EngineSuite.cs have: eight worlds built and
    // filled here, which is the pass's setup and no tick it measures. The pass before it is disposed first,
    // so its samplers' meters and its logs' threads are gone before the next eight are measured.
    private Action<long> ANewPassOf(
        ref CoreLoadWorlds? latestPass, TimeProvider time, bool withDiagnostics, bool capturing,
        DefDatabase defs)
    {
        latestPass?.Dispose();
        var pass = new CoreLoadWorlds(
            _coreLoadJobs, CoreLoadThreads, time, withDiagnostics, capturing, SampleCapacity,
            CoreLoadWorldsMeasuredTicks, defs);
        latestPass = pass;
        pass.Filled();

        return _ => pass.RunTick();
    }

    // The last pass of each variant holds eight worlds whose logs and samplers end with the suite.
    private void DisposeCoreLoadWorlds()
    {
        _withNoDiagnostics?.Dispose();
        _withCaptureOff?.Dispose();
        _withCaptureOn?.Dispose();
        _fromContent?.Dispose();
        _coreLoadJobs.Dispose();
    }

    private static Dictionary<string, long> WhatItsDiagnosticsDid(CoreLoadWorlds? latestPass) =>
        new(StringComparer.Ordinal)
        {
            [ZonesClosedCountName] = latestPass?.ZonesClosed ?? 0,
            [LogLinesWrittenCountName] = latestPass?.LinesWritten ?? 0,
            [LogLinesDroppedCountName] = latestPass?.LinesDropped ?? 0,
            [MetricSeriesCountName] = latestPass?.SeriesCount ?? 0,
        };
}
