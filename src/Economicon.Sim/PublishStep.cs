// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine's step that copies the tick's publications: each one a view has subscribed to, and nothing
/// else (design section 4.2). Every world whose modules registered a publication has it, and it runs after
/// every other system of <see cref="SystemPhase.Publish"/>, so what a frame takes is the tick as its last
/// system left it. It is also where the world records what the copy cost
/// (<see cref="World.PublicationCopyNanosecondSeries"/> and the three series beside it), so a host reads
/// the frame's promise off any world with publications.
/// </summary>
internal sealed class PublishStep : ISystem
{
    /// <summary>The module the engine registers the publish step under.</summary>
    internal const string EngineModule = "engine:publications";

    private const string StepId = "engine:publish";

    private const string EnginePack = "engine";

    private const long NanosecondsPerSecond = 1_000_000_000;

    private readonly WorldPublications _publications;
    private readonly TimeProvider _time;

    // Gauges rather than counters: each is what this tick's copy was, so a sample says what a frame of that
    // tick would have taken rather than what every tick since the last sample added up to. The wait count
    // is a gauge for the same reason - it is a total that has to read 0 on the tick a reader looks at it.
    private readonly Gauge<long> _copyNanoseconds;
    private readonly Gauge<long> _rows;
    private readonly Gauge<long> _bytes;
    private readonly Gauge<long> _simWaits;

    private PublishStep(WorldPublications publications, TimeProvider time, MetricSampler metrics)
    {
        _publications = publications;
        _time = time;

        var meter = metrics.CreateMeter(EnginePack);
        _copyNanoseconds = meter.CreateGauge<long>(World.PublicationCopyNanosecondSeries);
        _rows = meter.CreateGauge<long>(World.PublicationRowSeries);
        _bytes = meter.CreateGauge<long>(World.PublicationByteSeries);
        _simWaits = meter.CreateGauge<long>(World.PublicationSimWaitSeries);
    }

    /// <summary>
    /// The step as the schedule takes it, for a world whose systems are <paramref name="systems"/> so far,
    /// timed by <paramref name="time"/> - the clock the host handed the world - and recording on
    /// <paramref name="metrics"/>. It declares no store: each publication's own declared reads are granted
    /// around its copy, and a publication writes nothing.
    /// </summary>
    internal static SystemRegistration For(
        WorldPublications publications,
        List<SystemRegistration> systems,
        TimeProvider time,
        MetricSampler metrics)
    {
        var after = new List<NamespacedId>();
        foreach (var system in systems)
        {
            if (system.Declaration.Phase == SystemPhase.Publish)
            {
                after.Add(system.Declaration.Id);
            }
        }

        var step = new SystemDeclaration(
            new NamespacedId(StepId), SystemPhase.Publish, new PublishStep(publications, time, metrics))
        {
            After = after,
        };
        return new SystemRegistration(step, new NamespacedId(EngineModule), isEngineStep: true);
    }

    public void Run(in SystemContext context)
    {
        var started = _time.GetTimestamp();
        long rows = 0;
        long bytes = 0;
        long waits = 0;
        // All or nothing: every publication is copied before any is handed over. World.Advance runs a tick
        // that failed over again under the same number, so a publication handed over before another's copy
        // failed would refuse that number on the retry, and every tick after it, in place of the real cause
        // (work/m4-publication/progress.md, the fix after the final review).
        foreach (var publication in _publications.All)
        {
            publication.Copy();
        }

        foreach (var publication in _publications.All)
        {
            publication.HandOver(context.Tick);
            rows += publication.RowsLastCopied;
            bytes += publication.BytesLastCopied;
            waits += publication.SimWaits;
        }

        // Four readings a tick and nothing per row or per publication, so the numbers cost the copy a fixed
        // amount however large the world is.
        _copyNanoseconds.Record(this.NanosecondsSince(started));
        _rows.Record(rows);
        _bytes.Record(bytes);
        _simWaits.Record(waits);
    }

    // The rule every time in this engine's reports comes from (ScenarioMeasurement.Nanoseconds in
    // Economicon.Cli): through 128 bits, because a copy of ten seconds on a nanosecond clock already
    // overflows 64 in the product, and never through a floating-point number, which a tier L assembly may
    // not name at all (design section 5).
    private long NanosecondsSince(long started) =>
        (long)((Int128)(_time.GetTimestamp() - started) * NanosecondsPerSecond / _time.TimestampFrequency);
}
