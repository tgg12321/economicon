// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// The frames of a measuring pass that went over a threshold, each with the CPU zones its own frame closed:
/// why a frame was slow, in the report, instead of guessed (design section 9). A frame time is the interval
/// between GPU completions, and the GPU finishes a frame well after the CPU has moved on, so a frame's zones
/// are copied into a slot of its own when it is submitted and kept there until its own completion is
/// observed; only then is it known whether they are worth keeping (progress.md, T6).
/// </summary>
/// <remarks>
/// Every array is made once and nothing here allocates on the frame path, whether a frame is retained or
/// not. The zones are the frame thread's own CPU work: they say nothing about what the GPU did with the
/// commands the frame submitted.
/// </remarks>
internal sealed class FrameHitches
{
    /// <summary>
    /// The zones one frame may keep. The frame path closes four today - the pass's own frame and the host's
    /// pump, views and submission (<see cref="Economicon.Host.FrameZones"/>) - and this leaves room for the
    /// zones a game's views open inside them. A frame of more loses its oldest, which the profiler's ring
    /// does for it, and says how many (<see cref="FrameHitchReport.OmittedZones"/>).
    /// </summary>
    internal const int ZonesAFrame = 64;

    /// <summary>
    /// How many over-threshold frames the capture holds in full; past it a frame is only counted, as the
    /// tick capture's limit does it (<see cref="HitchCapture.Limit"/>). The first ones rather than the
    /// latest, so the capture never moves what it holds while frames are drawing.
    /// </summary>
    internal const int HitchesHeld = 16;

    private readonly Profiler _zones;
    private readonly TimeSpan _threshold;

    // One slot for every submission the renderer may hold, as the pass keeps its evidence in
    // (FramePass): a completion whose slot a newer frame has taken faults there before it reaches here.
    private readonly Submission[] _inFlight = new Submission[RendererSettings.MostFramesInFlight + 1];
    private readonly ZoneRecord[] _inFlightZones =
        new ZoneRecord[(RendererSettings.MostFramesInFlight + 1) * ZonesAFrame];

    private readonly Submission[] _held = new Submission[HitchesHeld];
    private readonly ZoneRecord[] _heldZones = new ZoneRecord[HitchesHeld * ZonesAFrame];

    // Zones the frame thread had closed when the last frame was submitted: a frame's zones are the ones it
    // closed while it drew, and the profiler counts from the start of the pass (Profiler.ZonesClosedOn).
    private long _closedBefore;

    internal FrameHitches(Profiler zones, TimeSpan threshold)
    {
        _zones = zones;
        _threshold = threshold;
    }

    /// <summary>Completed frames over the threshold, whether their zones were kept or only counted.</summary>
    internal int OverTheThreshold { get; private set; }

    /// <summary>Frames whose zones the capture holds in full: <see cref="HitchesHeld"/> at the most.</summary>
    internal int Captured { get; private set; }

    /// <summary>Zones of the frames it holds that their frame closed and their ring no longer held.</summary>
    internal int OmittedZones { get; private set; }

    /// <summary>
    /// Takes the frame the pass has just submitted, warm-up and measured alike: its zones go into the slot
    /// its completion will be read from, and every frame moves the zone count on, because the zones of the
    /// next frame are the ones closed after this one.
    /// </summary>
    /// <param name="frame">The submission the frame became.</param>
    /// <param name="startedTimestamp">
    /// The clock's reading when the CPU frame started: a zone's start is written as where in the frame it
    /// fell, so a reader sees the shape of the frame and not the age of the pass.
    /// </param>
    internal void Submitted(long frame, long startedTimestamp)
    {
        var closed = _zones.ZonesClosedOn(0);
        var ofTheFrame = closed - _closedBefore;
        _closedBefore = closed;

        var holds = _zones.RecordCountOn(0);
        var kept = (int)long.Min(ofTheFrame, holds);
        var slot = (int)(frame % _inFlight.Length);
        var into = slot * ZonesAFrame;
        for (var zone = 0; zone < kept; zone++)
        {
            _inFlightZones[into + zone] = _zones.GetRecordOn(0, holds - kept + zone);
        }

        _inFlight[slot] = new Submission
        {
            StartedTimestamp = startedTimestamp,
            ZoneCount = kept,
            ZonesOmitted = (int)(ofTheFrame - kept),
        };
    }

    /// <summary>
    /// Takes a completion the pass has just consumed. A frame over the threshold is counted, and its zones
    /// are moved out of its slot while the capture is under its limit.
    /// </summary>
    /// <param name="frame">The submission that completed.</param>
    /// <param name="evidence">What that submission drew and cost on the CPU.</param>
    /// <param name="interval">The GPU-inclusive interval the completion ended, which is the frame's time.</param>
    /// <param name="latestCompletion">
    /// The newest completion the renderer reported when this one was consumed: how far behind its own frame
    /// the observation was, which is reported and never taken off the interval (goal.md).
    /// </param>
    internal void Completed(long frame, in FrameEvidence evidence, TimeSpan interval, long latestCompletion)
    {
        if (interval <= _threshold)
        {
            return;
        }

        OverTheThreshold++;
        if (Captured == _held.Length)
        {
            return;
        }

        var slot = (int)(frame % _inFlight.Length);
        var submission = _inFlight[slot];
        Array.Copy(_inFlightZones, slot * ZonesAFrame, _heldZones, Captured * ZonesAFrame, submission.ZoneCount);
        _held[Captured] = submission with
        {
            Evidence = evidence,
            IntervalTicks = interval.Ticks,
            LatestCompletion = latestCompletion,
        };
        OmittedZones += submission.ZonesOmitted;
        Captured++;
    }

    /// <summary>
    /// What the capture holds, as the report carries it. Read once after the pass, so nothing it builds is
    /// measured and no frame pays for it.
    /// </summary>
    internal FrameHitchesReport Report()
    {
        var frames = new List<FrameHitchReport>(Captured);
        for (var capture = 0; capture < Captured; capture++)
        {
            frames.Add(TheFrameOf(capture));
        }

        return new FrameHitchesReport(
            NanosecondsOf(_threshold), OverTheThreshold, Captured, OverTheThreshold - Captured, OmittedZones,
            frames);
    }

    private static long NanosecondsOf(TimeSpan span) => span.Ticks * TimeSpan.NanosecondsPerTick;

    private FrameHitchReport TheFrameOf(int capture)
    {
        var held = _held[capture];
        var evidence = held.Evidence;
        return new FrameHitchReport(
            evidence.SubmittedFrame,
            evidence.ShownTick,
            NanosecondsOf(_threshold),
            NanosecondsOf(TimeSpan.FromTicks(held.IntervalTicks)),
            NanosecondsOf(evidence.CpuFrameTime),
            NanosecondsOf(evidence.CpuTimeToSubmit),
            held.LatestCompletion,
            evidence.DrawCalls,
            evidence.SpritesDrawn,
            evidence.MeshInstancesDrawn,
            held.ZonesOmitted,
            TheZonesOf(capture, held));
    }

    // Zones are held in the order they closed, which is innermost first; a reader wants them outermost
    // first, each inside the one before it, with how deep it ran beside it.
    private FrameZoneReport[] TheZonesOf(int capture, in Submission held)
    {
        var frequency = _zones.TimestampFrequency;
        var from = capture * ZonesAFrame;
        var closedIn = new int[held.ZoneCount];
        for (var zone = 0; zone < closedIn.Length; zone++)
        {
            closedIn[zone] = zone;
        }

        Array.Sort(closedIn, (left, right) => Outermost(from, left, right));

        var zones = new FrameZoneReport[closedIn.Length];
        for (var place = 0; place < zones.Length; place++)
        {
            var closed = closedIn[place];
            var record = _heldZones[from + closed];
            zones[place] = new FrameZoneReport(
                record.Name,
                DepthOf(from, closed, closedIn.Length),
                ScenarioMeasurement.Nanoseconds(record.Start - held.StartedTimestamp, frequency),
                ScenarioMeasurement.Nanoseconds(record.Duration, frequency));
        }

        return zones;
    }

    // Outermost first: where it started, then the longer of two that started together, and where even their
    // spans read the same the one that closed later, which is the one the other ran inside.
    private int Outermost(int from, int left, int right)
    {
        var one = _heldZones[from + left];
        var other = _heldZones[from + right];
        if (one.Start != other.Start)
        {
            return one.Start.CompareTo(other.Start);
        }

        return one.Duration == other.Duration
            ? right.CompareTo(left)
            : other.Duration.CompareTo(one.Duration);
    }

    // How many of the frame's zones contain this one. A record says when it started and how long it took and
    // nothing about what it ran inside, and the frame's zones are few, so each is read against the rest.
    private int DepthOf(int from, int closed, int count)
    {
        var zone = _heldZones[from + closed];
        var ends = zone.Start + zone.Duration;
        var depth = 0;
        for (var other = 0; other < count; other++)
        {
            var around = _heldZones[from + other];
            var aroundEnds = around.Start + around.Duration;
            if (around.Start > zone.Start || aroundEnds < ends)
            {
                continue;
            }

            // Two zones the clock could not tell apart nest by the order they closed in: a zone closes after
            // everything that ran inside it.
            if (around.Start < zone.Start || aroundEnds > ends || other > closed)
            {
                depth++;
            }
        }

        return depth;
    }

    // One submitted frame's place in the capture: where its CPU frame started, how many of its zones the
    // slot took and how many its ring had already dropped, and - once it has completed - what it drew and
    // how long the interval its completion ended was.
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Submission
    {
        internal FrameEvidence Evidence { get; init; }

        internal long StartedTimestamp { get; init; }

        internal long IntervalTicks { get; init; }

        internal long LatestCompletion { get; init; }

        internal int ZoneCount { get; init; }

        internal int ZonesOmitted { get; init; }
    }
}
