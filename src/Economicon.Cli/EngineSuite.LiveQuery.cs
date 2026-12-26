// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's live state query, <c>engine:live-query</c>, and the pass it runs: the default page of a
/// million-row by four-column store of a world in this process, timed from the call to the finished JSON
/// (work/m2-queries-watches/goal.md, *How it is measured*). In a file of its own, as the suite's other
/// scenarios are (EngineSuite.FieldImage.cs, whose tick is one operation rather than a world tick too).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The name of the live-query scenario, which a host names to run it alone.</summary>
    public const string LiveQueryName = $"{Name}:live-query";

    // Its tick is one query of tens of microseconds, so the counts are fixed-math's and for its reasons: an
    // odd count of measured ticks puts the median on the middle tick rather than the lower of two, 101 is
    // the first odd count whose 99th percentile is not the slowest tick, and five warm-up ticks are enough
    // where there is no compilation tier to climb.
    private const int LiveQueryWarmUpTicks = 5;
    private const int LiveQueryMeasuredTicks = 101;

    // What one query may allocate. The zero-byte rule holds for a tick of a world and not for a tool path
    // the engine has no way of running without allocating: WorldStateJson.Write writes through a
    // Utf8JsonWriter it makes per call, and the public query API takes no writer, so a query cannot reuse
    // one. Measured on the owner's PC at 5,376 bytes a query in Release and 5,408 in Debug (progress.md,
    // T9); the allowance is the next whole kibibyte above both, so a query that allocated anything else
    // fails here rather than being read as normal, as field-image's measured allowance does.
    private const int LiveQueryBytesAllowedPerTick = 6 * 1_024;

    // Room for the whole answer, so no tick grows the stream: a default page of twenty rows of four 8-byte
    // columns with the query, the store's ID and the totals beside it is some hundreds of bytes.
    private const int LiveQueryAnswerBytes = 4_096;

    // The one stream every query of every pass writes into, rewound before each: a tick that allocated its
    // own would be measuring the allocation (the performance rule). Made publicly visible by its capacity,
    // so what the pass produced can be read back out of its buffer.
    private readonly MemoryStream _liveQueryAnswer = new(LiveQueryAnswerBytes);

    private MetricSampler? _liveQueryMetrics;
    private JsonLinesLog? _liveQueryLog;

    // The scenario as the suite hands it over.
    private BenchmarkScenario LiveQueryScenario() =>
        new(LiveQueryName, LiveQueryWarmUpTicks, LiveQueryMeasuredTicks, QueryBudget, StartLiveQuery)
        {
            // The page the pass's last query answered, read back out of the JSON it wrote: a pass that
            // answered a page of another size, or asked of an empty store, says so in its own report.
            Produced = LiveQueryProduced,
            BytesAllowedPerTick = LiveQueryBytesAllowedPerTick,
        };

    // A world of the engine's autosave-load module alone: its grid is the million rows by four 8-byte
    // columns the goal names (hash-load's shape), filled as the world is built and written by no system, so
    // the pass needs no fill tick and every query of it answers the same page. The world is never advanced
    // during a pass: the measured work is the query and the module has no system whose tick would change
    // what the query reads.
    private Action<long> StartLiveQuery(TimeProvider time)
    {
        var metrics = new MetricSampler(RingCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var world = new WorldBuilder([new AutosaveLoadModule()])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(time, RingCapacity),
            Jobs = _worldJobs,
            ChunkSize = JobsLoad.ScenarioChunkSize,
            MaximumLiveEntityIds = MaximumLiveEntityIds,

            // One tick's times: the world does not tick in a pass, and a builder asks for the room anyway.
            TimedTickCapacity = 1,
            ChecksStoreAccess = ChecksStoreAccess,
        }.Build();

        // A pass of its own for every start, as the suite's world scenarios have: the sampler holds its
        // meters and the log its thread until they are disposed, so the pass before this one goes now and
        // the last one on dispose.
        _liveQueryMetrics?.Dispose();
        _liveQueryLog?.Dispose();
        _liveQueryMetrics = metrics;
        _liveQueryLog = log;

        // Parsed and taken once here, where nothing is measured: what a tick costs is the query itself.
        var query = AStoreQueryOf(AutosaveLoadModule.GridId);
        var page = SnapshotBounds.TheLimits.FirstPage;
        var answer = _liveQueryAnswer;

        return _ =>
        {
            answer.SetLength(0);
            WorldStateJson.Write(world, query, page, answer, DecimalNumberPrinter.Text);
        };
    }

    // The pass's sampler, its log and the stream its queries wrote into, as the publication pair's parts are
    // disposed together: in one method, so the suite's Dispose stays inside the branch count the build
    // allows.
    private void DisposeLiveQuery()
    {
        _liveQueryMetrics?.Dispose();
        _liveQueryLog?.Dispose();
        _liveQueryAnswer.Dispose();
    }

    // Read off the answer once, after the pass: the rows of the page, the rows of the whole store and the
    // bytes of JSON the last query wrote.
    private string LiveQueryProduced()
    {
        var answer = _liveQueryAnswer;
        using var written = JsonDocument.Parse(answer.GetBuffer().AsMemory(0, (int)answer.Length));
        var rows = written.RootElement.GetProperty("rows").GetArrayLength();
        var total = written.RootElement.GetProperty("total").GetInt64();

        return FormattableString.Invariant($"{rows} rows of {total}, {answer.Length} bytes of JSON");
    }
}
