// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// One pass of <c>snapshot-diff</c>: two snapshots of <c>autosave-load</c>'s world, written once to files of
/// their own and a few cells of its large grid apart, compared out of those files. The worlds, the fill and
/// the files are made here, before the pass's first tick, so what a tick costs is opening both files,
/// reading, checking and decompressing both states, walking every store of them and writing the page of
/// differences and its total as JSON (goal.md, <c>How it is measured</c>, diff).
/// </summary>
internal sealed class DiffLoad : IDisposable
{
    // Room for the page's JSON without a grow: a handful of differences of a store, a row, a field and two
    // values each come to a few hundred bytes.
    private const int ReportBytes = 4 * 1_024;

    private const int MetricCapacity = 8;

    private const int GridRows = AutosaveLoadModule.ScenarioGridWidth * AutosaveLoadModule.ScenarioGridHeight;

    // The cells the second snapshot holds one higher: the grid's first row, a row in its middle and its
    // last, each in a column of its own. A comparison that stopped at the first difference, or read only the
    // opening of the store, would miss two of the three.
    private static readonly (int Row, int Column)[] TheCellsApart =
    [
        (0, 0),
        (GridRows / 2, 2),
        (GridRows - 1, AutosaveLoadModule.Columns - 1),
    ];

    private readonly AutosaveSaving _saving;
    private readonly StatePage _page;
    private readonly JsonLinesLog _log;

    // A sampler holds one series of a name, and every world registers the engine's own metrics, so each of
    // the pass's three worlds gets a sampler of its own.
    private readonly MetricSampler _savedMetrics = new(MetricCapacity);
    private readonly MetricSampler _firstMetrics = new(MetricCapacity);
    private readonly MetricSampler _secondMetrics = new(MetricCapacity);
    private readonly string _first;
    private readonly string _second;
    private readonly World _intoFirst;
    private readonly World _intoSecond;
    private readonly MemoryStream _report = new(ReportBytes);

    /// <summary>
    /// Builds and fills the world, writes the two snapshots, and builds the pair of worlds every comparison
    /// of the pass restores the two states into. <paramref name="jobs"/> is the pool the fill splits its work
    /// over and stays the caller's to dispose; <paramref name="saving"/> gives the chunk and the limits
    /// <c>autosave-load</c>'s own saves use, so the files compared here are the files that scenario writes.
    /// </summary>
    public DiffLoad(TimeProvider time, JobScheduler jobs, int threads, AutosaveSaving saving, StatePage page)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(saving);
        _saving = saving;
        _page = page;

        // To nowhere, as every world scenario's log goes (AutosaveLoad).
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _first = ASnapshotFile("first");
        _second = ASnapshotFile("second");
        StateBytes = WriteTheTwoSnapshots(time, jobs, threads);

        // The states are restored into worlds of their own, which a comparison needs two of. Neither is
        // filled: a restore replaces every store's rows, so the fill would only be thrown away.
        _intoFirst = BuildWorld(time, jobs, threads, _firstMetrics, filling: false);
        _intoSecond = BuildWorld(time, jobs, threads, _secondMetrics, filling: false);
        FirstBytes = new FileInfo(_first).Length;
        SecondBytes = new FileInfo(_second).Length;
    }

    /// <summary>The size of the first of the two snapshot files every comparison of the pass reads.</summary>
    public long FirstBytes { get; }

    /// <summary>The size of the second one.</summary>
    public long SecondBytes { get; }

    /// <summary>
    /// The uncompressed bytes of state behind each file: what a comparison has to decompress and walk, and
    /// the size the goal states the two snapshots at.
    /// </summary>
    public long StateBytes { get; }

    /// <summary>How many differences the last comparison found in all, the page's and the rest.</summary>
    public int Total { get; private set; }

    /// <summary>
    /// Reads both snapshots back, compares the two states and writes the page of differences, into the one
    /// report stream.
    /// </summary>
    public void RunDiff()
    {
        _report.SetLength(0);
        using var first = File.OpenRead(_first);
        using var second = File.OpenRead(_second);
        var differences = SavedWorldStateDiff.Between(
            first,
            second,
            _saving.MaxChunkBytes,
            _saving.MaxUncompressedBytes,
            _intoFirst,
            _intoSecond,
            _page);
        DiffReportJson.Write(differences, _report);
        Total = differences.Total;
    }

    /// <summary>
    /// What the last comparison found and what it cost to find it: a reader of the report sees the pass
    /// compared the two states it says, and over how many bytes of snapshot.
    /// </summary>
    public string WhatItCompared()
    {
        var found = FormattableString.Invariant($"{Total} differences and {_report.Length} bytes of JSON");
        return FormattableString.Invariant(
            $"{found}, over files of {FirstBytes} and {SecondBytes} bytes holding {StateBytes} bytes of state each");
    }

    public void Dispose()
    {
        _report.Dispose();
        _secondMetrics.Dispose();
        _firstMetrics.Dispose();
        _savedMetrics.Dispose();
        _log.Dispose();
        File.Delete(_first);
        File.Delete(_second);
    }

    private static string ASnapshotFile(string which) => Path.Combine(
        Path.GetTempPath(),
        FormattableString.Invariant($"economicon-snapshot-diff-{which}-{Guid.NewGuid():N}.snapshot"));

    // The cells the two states part at, raised in the world the second snapshot is written from.
    private static void Part(World world)
    {
        var grid = (TableStore)world.GetStore(AutosaveLoadModule.GridId);
        foreach (var (row, column) in TheCellsApart)
        {
            grid.Write<long>(column)[row]++;
        }
    }

    // Writes the world's state to the file and answers how many uncompressed bytes of it there were.
    private static long WriteSnapshot(string file, World world, int chunkSizeBytes)
    {
        using var to = File.Create(file);
        var snapshot = WorldSnapshot.Of(world);
        var bytes = 0L;
        for (var store = 0; store < snapshot.StoreCount; store++)
        {
            bytes += snapshot.GetStore(store).Bytes.Length;
        }

        snapshot.WriteTo(to, chunkSizeBytes);
        return bytes;
    }

    // One world, saved before and after the few cells are raised: every other store of the two snapshots
    // holds the same bytes, so what the comparison has to find is those cells and nothing else. The two
    // states are the same size, the raised cells being three longs already there, so one figure says both.
    private long WriteTheTwoSnapshots(TimeProvider time, JobScheduler jobs, int threads)
    {
        var world = BuildWorld(time, jobs, threads, _savedMetrics, filling: true);
        var bytes = WriteSnapshot(_first, world, _saving.ChunkSizeBytes);
        Part(world);
        WriteSnapshot(_second, world, _saving.ChunkSizeBytes);
        return bytes;
    }

    // autosave-load's own world, built the way that scenario builds it (AutosaveLoad.BuildAndFill):
    // core-load's entities and systems beside the large grid the snapshots copy.
    private World BuildWorld(
        TimeProvider time, JobScheduler jobs, int threads, MetricSampler metrics, bool filling)
    {
        var core = new CoreLoadModule();
        var world = new WorldBuilder([core, new AutosaveLoadModule()])
        {
            Seed = new WorldSeed(1),
            Time = time,
            Log = _log,
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 8, threads),
            Jobs = jobs,
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            MaximumLiveEntityIds = core.Entities,
            StartingEntityRows = core.EntitiesPerArchetype,
            StartingEntityCommands = core.ChurnPerTick,

            // No world of the pass ticks: every comparison reads the two snapshots on disk, so one tick's
            // times is all the room the builder needs.
            TimedTickCapacity = 1,
            CheckpointInterval = 1,
            HashTickCapacity = 1,
            ChecksStoreAccess = false,
        }.Build();
        for (var fill = 0; filling && fill < core.FillTicks; fill++)
        {
            world.Advance();
        }

        return world;
    }
}
