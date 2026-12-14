// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's publication scenarios: <c>engine:publish-load-no-view</c>, a world of 100,000 entities whose
/// places nobody is watching, and <c>engine:publish-load</c>, the same world and the same ticks with a view
/// subscribed and a reader thread standing in for the frame. The difference between the two medians is what
/// the copy at the tick boundary costs, which is the number the goal's budget is stated on
/// (work/m4-publication/goal.md, *Performance*). In a file of its own, as the core-load family is.
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The name of the pass the watched one's cost is read against.</summary>
    public const string PublishLoadNoViewName = $"{Name}:publish-load-no-view";

    /// <summary>The name of the scenario the goal's budget is about.</summary>
    public const string PublishLoadName = $"{Name}:publish-load";

    // The report's names for what a pass of publish-load did beside its times.
    private const string PublishedRowCountName = "publishedRowCount";
    private const string ReaderTakeCountName = "readerTakeCount";

    private MetricSampler? _publishLoadMetrics;
    private JsonLinesLog? _publishLoadLog;
    private World? _publishLoadWorld;
    private PublishLoadReader? _publishLoadReader;

    /// <summary>
    /// The entities the world of the latest pass of either publication scenario holds; none until one has
    /// run. Every tick removes as many entities as it spawns, so a pass ends at the size it churns at and a
    /// lost spawn or removal shows here.
    /// </summary>
    public int PublishLoadLiveCount => _publishLoadWorld?.Entities.LiveCount ?? 0;

    /// <summary>
    /// How many publications the world of the latest pass copied: one for the watched pass and none for the
    /// pass nobody watches, which is what makes the two a pair.
    /// </summary>
    public int PublishLoadCopiedCount => CopiedPublicationsOf(_publishLoadWorld);

    /// <summary>
    /// How many publications the reader thread of the latest pass took; none for the pass with no view, and
    /// none until one has run. A reader that falls behind loses publications, so this is at most the ticks
    /// the pass ran and says the reader really was taking throughout.
    /// </summary>
    public long PublishLoadTakeCount => _publishLoadReader?.Takes ?? 0;

    // The pair, in the order one pass of the suite runs them: the unwatched world first, because what the
    // watched one's median may add is read against it (ScenarioJudgement).
    private BenchmarkScenario[] PublishLoadPair() => [PublishLoadScenarioOf(watched: false), PublishLoadScenarioOf(watched: true)];

    private BenchmarkScenario PublishLoadScenarioOf(bool watched) =>
        new(
            watched ? PublishLoadName : PublishLoadNoViewName,
            PublishLoadWarmUpTicks,
            PublishLoadMeasuredTicks,
            PublishLoadBudget,
            time => this.StartPublishLoad(time, watched))
        {
            Systems = () => SystemTimesOf(_publishLoadWorld),
            StateHashes = () => StateHashesOf(_publishLoadWorld),

            // What the copy took, what it handed over and what the two sides waited, in report fields of
            // their own (goal.md, *Done when*, item 7). Read off the world's own metric series, so the
            // numbers in the report are the numbers any world with publications shows.
            Publications = this.PublishLoadPublications,

            // The rows a tick published and the publications the reader took, each a number of its own: the
            // first says the copy really covered every entity, the second that a reader was taking from
            // another thread throughout (goal.md, *Done when*, item 7).
            Counts = this.PublishLoadCounts,

            // The copy's budget, for the watched pass alone: what its median may add over the median of the
            // same world nobody watches (EngineSuite.PublishLoadBudgets.cs).
            AddedCostLimit = watched ? WithinHalfAMillisecondOfTheUnwatchedWorld : null,
        };

    // Out of the scenario above so its list of fields stays short, as core-load's counts are.
    private Dictionary<string, long> PublishLoadCounts() =>
        new(StringComparer.Ordinal)
        {
            [LiveEntityCountName] = PublishLoadLiveCount,
            [PublishedRowCountName] = this.PublishLoadRowsLastTick(),
            [ReaderTakeCountName] = PublishLoadTakeCount,
        };

    // The rows the latest pass's last tick published, read off the world's own metric series: 0 for the
    // pass nobody watches.
    private long PublishLoadRowsLastTick()
    {
        var rows = SamplesOf(_publishLoadMetrics, World.PublicationRowSeries);
        return rows.Length == 0 ? 0 : rows[^1];
    }

    // What the publications of the latest pass cost it: the world's own three series over the ticks its
    // sampler still holds, which are the measured ticks (PublishLoadSampleCapacity), with the two wait
    // counts beside them.
    private ScenarioPublications PublishLoadPublications() =>
        new(
            SamplesOf(_publishLoadMetrics, World.PublicationCopyNanosecondSeries),
            SamplesOf(_publishLoadMetrics, World.PublicationRowSeries),
            SamplesOf(_publishLoadMetrics, World.PublicationByteSeries),
            PublishLoadCopiedCount,
            SimWaitsOf(_publishLoadMetrics),
            _publishLoadReader?.Waits ?? 0);

    // A pass of its own for every start, as the suite's other world scenarios have: the world a pass churns
    // is built and filled in its own start, so the first tick of a pass costs what the last one does. The
    // reader's buffers, its subscription and its thread are made here too, before the warm-up, so a measured
    // tick allocates nothing for them.
    private Action<long> StartPublishLoad(TimeProvider time, bool watched)
    {
        var module = new PublishLoadModule();
        var metrics = new MetricSampler(PublishLoadSampleCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var world = new WorldBuilder([module])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(time, RingCapacity),
            Jobs = _worldJobs,
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            MaximumLiveEntityIds = module.Entities,
            StartingEntityRows = module.EntitiesPerArchetype,
            StartingEntityCommands = module.ChurnPerTick,
            TimedTickCapacity = PublishLoadMeasuredTicks,
            ChecksStoreAccess = ChecksStoreAccess,
            HashesEveryStoreEveryTick = HashesEveryStoreEveryTick,
        }.Build();
        for (var fill = 0; fill < module.FillTicks; fill++)
        {
            world.Advance();
        }

        this.DisposePublishLoad();
        _publishLoadMetrics = metrics;
        _publishLoadLog = log;
        _publishLoadWorld = world;
        if (watched)
        {
            this.WatchPublishLoad(world, module);
        }

        return _ => world.Advance();
    }

    // The view the watched pass publishes to: buffers of the reader's own, sized to the entities the world
    // holds, with room for the values of the tick before, and a thread taking from them throughout.
    private void WatchPublishLoad(World world, PublishLoadModule module)
    {
        var handover = new PublicationHandover<PublishLoadPlace>(
            PublicationHandover<PublishLoadPlace>.MinimumBufferCount, module.Entities, previousValues: true);
        world.Subscribe(
            PublishLoadModule.PlacesId,
            new Publication<PublishLoadPlace>(handover, new PublishLoadPlaceWriter()));
        _publishLoadReader = PublishLoadReader.Taking(handover);
    }

    // The reader's thread first: it reads the hand-over the world publishes into, so it stops before the
    // pass that made it is let go of.
    private void DisposePublishLoad()
    {
        _publishLoadReader?.Dispose();
        _publishLoadReader = null;
        _publishLoadMetrics?.Dispose();
        _publishLoadLog?.Dispose();
    }

    // How many of a world's publications it has copied, which is 0 for a world nobody subscribed to and
    // none at all before a pass has run.
    private static int CopiedPublicationsOf(World? world)
    {
        if (world is null)
        {
            return 0;
        }

        var copied = 0;
        for (var order = 0; order < world.PublicationCount; order++)
        {
            if (world.CopyCountOf(world.GetPublication(order)) > 0)
            {
                copied++;
            }
        }

        return copied;
    }

    // The sim side's wait count over the pass: the largest its series reached, which is the total, and 0
    // before a pass has run. The frame's promise is that it stays 0 (design section 4.2).
    private static long SimWaitsOf(MetricSampler? metrics)
    {
        var waits = SamplesOf(metrics, World.PublicationSimWaitSeries);
        var most = 0L;
        foreach (var sample in waits)
        {
            most = long.Max(most, sample);
        }

        return most;
    }

    // Every held sample of one of a sampler's series, found by name, and none when the sampler has no such
    // series - which is every world whose modules registered no publication. Read once after a pass, so the
    // search costs no measured tick anything.
    private static long[] SamplesOf(MetricSampler? metrics, string series)
    {
        if (metrics is null)
        {
            return [];
        }

        for (var at = 0; at < metrics.SeriesCount; at++)
        {
            if (!string.Equals(metrics.GetSeriesName(at), series, StringComparison.Ordinal))
            {
                continue;
            }

            var samples = new long[metrics.SampleCount];
            for (var sample = 0; sample < samples.Length; sample++)
            {
                samples[sample] = metrics.GetValue(at, sample);
            }

            return samples;
        }

        return [];
    }
}
