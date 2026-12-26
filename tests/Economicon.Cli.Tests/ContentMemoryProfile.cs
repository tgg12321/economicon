// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>Two passes over the same warmed fixture. Only the retained-size pass collects at boundaries.</summary>
internal sealed class ContentMemoryProfile(PatchedContentLoad fixture)
{
    private readonly DefTypeRegistry _types = ModuleDefTypes.Of(new ContentReadModule());
    private readonly RuleValueCatalogue _values = new([]);
    private readonly List<Sample> _samples = new(8);
    private readonly List<long> _live = new(7);
    private long[] _promoted = [];
    private long _result;

    public int StageCount => _live.Count;

    public long PeakLiveBytes => _live.Max();

    public void Measure()
    {
        fixture.RunTick();
        MeasureCounters();
        MeasureLive();
    }

    private void MeasureCounters()
    {
        using var events = new Promotions();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);
        events.WaitFor(1);
        var start = events.Bytes.Count;
        Record(ContentStage.None);
        var result = Load(Record);
        var count = _samples[^1].Collections - _samples[0].Collections;
        events.WaitFor(start + count);
        _promoted = events.Bytes.Skip(start).Take(count).ToArray();
        GC.KeepAlive(result);
    }

    private void Record(ContentStage stage) =>
        _samples.Add(new Sample(stage, GC.GetAllocatedBytesForCurrentThread(), GC.GetTotalPauseDuration(),
            GC.CollectionCount(0)));

    private void MeasureLive()
    {
        long baseline = 0;
        void SampleLive(ContentStage stage)
        {
            if (_samples[_live.Count + 1].Stage != stage)
            {
                throw new InvalidOperationException("The two loads ran different stages.");
            }

            _live.Add(LiveBytes() - baseline);
        }

        ContentStageWatch watch = SampleLive;
        baseline = LiveBytes();
        var result = Load(watch);
        _result = LiveBytes() - baseline;
        GC.KeepAlive(result);
    }

    private static long LiveBytes()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        var after = GC.GetGCMemoryInfo(GCKind.FullBlocking);
        return after.HeapSizeBytes - after.FragmentedBytes;
    }

    // Let the measurement of the returned load see neither the packs nor this frame.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private ContentLoad Load(ContentStageWatch watch)
    {
        using var packs = PackSet.OpenWatched(fixture.Sources, watch: watch);
        var result = ContentLoad.Watched(packs, _types, _values, watch);
        if (!result.Ok || result.Defs.Length != 24_500 || result.ReferencesResolved != 49_000)
        {
            throw new InvalidOperationException("The patched fixture did not load completely.");
        }

        return result;
    }

    public string Json() => new JsonObject
    {
        ["Definitions"] = 24_500,
        ["Boundary"] = "Before opening packs through Checks. Peak is max live delta after full GC at stage ends, "
            + "excluding intra-stage spikes. Finished result alone after pack disposal. No world created.",
        ["Counters"] = "Separate unforced load. Loader thread allocations, process pauses and GCHeapStats "
            + "promotions from generations 0 and 1 by collection count.",
        ["ServerGC"] = System.Runtime.GCSettings.IsServerGC,
        [nameof(PeakLiveBytes)] = PeakLiveBytes,
        ["FinishedResultLiveBytes"] = _result,
        ["AllocatedBytes"] = _samples[^1].Allocated - _samples[0].Allocated,
        ["PromotedBytes"] = _promoted.Sum(),
        ["PauseMilliseconds"] = (_samples[^1].Pause - _samples[0].Pause).TotalMilliseconds,
        ["Stages"] = new JsonArray(Enumerable.Range(1, StageCount).Select(StageData).ToArray()),
    }.ToJsonString();

    private JsonNode StageData(int index)
    {
        var before = _samples[index - 1];
        var end = _samples[index];
        return new JsonObject
        {
            ["Stage"] = end.Stage.ToString(),
            ["LiveBytes"] = _live[index - 1],
            ["AllocatedBytes"] = end.Allocated - before.Allocated,
            ["PromotedBytes"] = _promoted.Skip(before.Collections - _samples[0].Collections)
                .Take(end.Collections - before.Collections).Sum(),
            ["PauseMilliseconds"] = (end.Pause - before.Pause).TotalMilliseconds,
        };
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
    private readonly record struct Sample(ContentStage Stage, long Allocated, TimeSpan Pause, int Collections);

    // The test host disables concurrent GC. One heap-stats event per collection, delivered asynchronously.
    private sealed class Promotions : EventListener
    {
        public ConcurrentQueue<long> Bytes { get; } = new();

        public void WaitFor(int count) =>
            Assert.That(SpinWait.SpinUntil(() => Bytes.Count >= count, TimeSpan.FromSeconds(60)), Is.True,
                "Missing GCHeapStats events");

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name.Equals("Microsoft-Windows-DotNETRuntime", StringComparison.Ordinal))
            {
                EnableEvents(eventSource, EventLevel.Informational, (EventKeywords)1);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            // GCHeapStats_V2 starts with (size, promoted) for each generation.
            if (eventData.EventId == 4 && eventData.Payload is { Count: >= 4 } data)
            {
                Bytes.Enqueue(checked((long)((ulong)data[1]! + (ulong)data[3]!)));
            }
        }
    }
}
