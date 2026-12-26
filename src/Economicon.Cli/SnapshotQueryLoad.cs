// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.DrivenHost;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// One pass of <c>snapshot-query</c>: <c>autosave-load</c>'s world, a snapshot of it written once to a file
/// of its own, and the default page of its large grid answered out of that file. The world, the fill and the
/// file are made here, before the pass's first tick, so what a tick costs is opening the file, reading,
/// checking and decompressing what the page needs, and the JSON (goal.md, <c>How it is measured</c>,
/// snapshot query).
/// </summary>
internal sealed class SnapshotQueryLoad : IDisposable
{
    // Room for the page's JSON without a grow: twenty rows of four numbers come to a few hundred bytes.
    private const int AnswerBytes = 4 * 1_024;

    private readonly AutosaveSaving _saving;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly World _world;
    private readonly string _file;
    private readonly MemoryStream _answer = new(AnswerBytes);
    private readonly StateQuery _query;
    private readonly StatePage _page;

    /// <summary>
    /// Builds and fills the world, then writes its snapshot to a file of its own.
    /// <paramref name="jobs"/> is the pool the fill splits its work over and stays the caller's to dispose;
    /// <paramref name="saving"/> gives the chunk and the limits <c>autosave-load</c>'s own saves use, so the
    /// file read back here is the file that scenario writes.
    /// </summary>
    public SnapshotQueryLoad(
        TimeProvider time,
        JobScheduler jobs,
        int threads,
        AutosaveSaving saving,
        StateQuery query,
        StatePage page)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(saving);
        _saving = saving;
        _query = query;
        _page = page;

        // To nowhere, as every world scenario's log goes (AutosaveLoad).
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8);
        _world = BuildAndFill(time, jobs, threads);
        _file = Path.Combine(
            Path.GetTempPath(),
            FormattableString.Invariant($"economicon-snapshot-query-{Guid.NewGuid():N}.snapshot"));
        using (var to = File.Create(_file))
        {
            WorldSnapshot.Of(_world).WriteTo(to, saving.ChunkSizeBytes);
        }

        FileBytes = new FileInfo(_file).Length;
    }

    /// <summary>The size of the snapshot file every query of the pass reads.</summary>
    public long FileBytes { get; }

    /// <summary>What the last query read of that file before it had its page.</summary>
    public long BytesRead { get; private set; }

    /// <summary>Reads the snapshot back and answers the query from it, into the one answer stream.</summary>
    public void RunQuery()
    {
        _answer.SetLength(0);
        using var from = File.OpenRead(_file);
        BytesRead = SavedWorldStateJson.WriteFrom(
            from,
            _saving.MaxChunkBytes,
            _saving.MaxUncompressedBytes,
            _world,
            _query,
            _page,
            _answer,
            DecimalNumberPrinter.Text);
    }

    /// <summary>
    /// The page the last query answered, the rows the store holds, and what the query read of the file: a
    /// reader of the report sees the pass queried the world it says and paid for the page, not the file.
    /// </summary>
    public string WhatItAnswered()
    {
        using var written = JsonDocument.Parse(_answer.GetBuffer().AsMemory(0, (int)_answer.Length));
        var rows = written.RootElement.GetProperty("rows").GetArrayLength();
        var total = written.RootElement.GetProperty("total").GetInt64();

        return FormattableString.Invariant(
            $"{rows} rows of {total}, {_answer.Length} bytes of JSON, read {BytesRead} of {FileBytes} bytes of the snapshot");
    }

    public void Dispose()
    {
        _answer.Dispose();
        _metrics.Dispose();
        _log.Dispose();
        File.Delete(_file);
    }

    // autosave-load's own world, built and filled the way that scenario builds and fills it
    // (AutosaveLoad.BuildAndFill): core-load's entities and systems beside the large grid the snapshot
    // copies.
    private World BuildAndFill(TimeProvider time, JobScheduler jobs, int threads)
    {
        var core = new CoreLoadModule();
        var world = new WorldBuilder([core, new AutosaveLoadModule()])
        {
            Seed = new WorldSeed(1),
            Time = time,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(time, capacity: 8, threads),
            Jobs = jobs,
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            MaximumLiveEntityIds = core.Entities,
            StartingEntityRows = core.EntitiesPerArchetype,
            StartingEntityCommands = core.ChurnPerTick,

            // The world does not tick in a pass: every query reads the snapshot on disk, so one tick's times
            // is all the room the builder needs.
            TimedTickCapacity = 1,
            CheckpointInterval = 1,
            HashTickCapacity = 1,
            ChecksStoreAccess = false,
        }.Build();
        for (var fill = 0; fill < core.FillTicks; fill++)
        {
            world.Advance();
        }

        return world;
    }
}
