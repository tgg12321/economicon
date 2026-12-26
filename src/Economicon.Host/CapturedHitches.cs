// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Host;

/// <summary>
/// The frames of a run that went over a budget, each with the profiler zones that frame was in: why a frame
/// was slow, read off the run instead of guessed (design section 9). A game arms it with
/// <see cref="GameHost.CaptureHitchesOver"/>; until a frame goes over, a frame costs it one comparison and
/// nothing is captured.
/// </summary>
/// <remarks>
/// Every array is taken once, when the capture is armed: a run of ten thousand hitches holds no more than a
/// run of one, and no frame allocates, whether it is captured or not. The zones are the frame thread's own
/// CPU work - they say nothing about what the GPU then did with the commands the frame submitted - and a
/// build with zones compiled out captures a hitch with none of them (GameHost.Zones.cs).
/// </remarks>
public sealed class CapturedHitches
{
    /// <summary>
    /// The zones one hitch may keep. The frame path closes three - the host's pump, views and submission -
    /// and this leaves room for the zones a game's own views open inside them, as the measuring pass's
    /// capture does (Economicon.Cli.FrameHitches). A frame of more loses its oldest, which the profiler's
    /// ring does for it, and the hitch says how many (<see cref="Hitch.ZonesOmitted"/>).
    /// </summary>
    public const int ZonesAHitch = 64;

    /// <summary>
    /// How many over-budget frames the capture holds in full; past it a frame is only counted
    /// (<see cref="Total"/>). The first ones rather than the latest, so the capture never moves what it
    /// holds while a frame is drawing and a reader never sees a hitch change under it.
    /// </summary>
    public const int HitchesHeld = 16;

    private const long NanosecondsPerSecond = 1_000_000_000;

    private readonly Profiler _zones;
    private readonly Hitch[] _held = new Hitch[HitchesHeld];
    private readonly HitchZone[] _heldZones = new HitchZone[HitchesHeld * ZonesAHitch];

    // Zones the frame thread had closed when the last frame ended: a frame's zones are the ones it closed
    // while it drew, and the profiler counts from the start of the run (Profiler.ZonesClosedOn).
    private long _closedBefore;

    internal CapturedHitches(Profiler zones, TimeSpan budget)
    {
        _zones = zones;
        this.Budget = budget;
    }

    /// <summary>What a frame had to pass to be a hitch, as the game that armed the capture set it.</summary>
    public TimeSpan Budget { get; }

    /// <summary>Frames over the budget, whether their zones were kept or only counted.</summary>
    public int Total { get; private set; }

    /// <summary>Frames whose zones the capture holds in full: <see cref="HitchesHeld"/> at the most.</summary>
    public int Captured { get; private set; }

    /// <summary>One of the hitches held in full, the oldest first.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The capture holds no hitch there.</exception>
    public Hitch GetHitch(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Captured);

        return _held[index];
    }

    /// <summary>One zone of a hitch held in full, in the order the frame closed them.</summary>
    /// <exception cref="ArgumentOutOfRangeException">That hitch holds no zone there.</exception>
    public HitchZone GetZone(int hitch, int zone)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(zone);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(zone, GetHitch(hitch).ZoneCount);

        return _heldZones[(hitch * ZonesAHitch) + zone];
    }

    /// <summary>
    /// Takes the frame the host has just finished: a frame over the budget is counted, and its zones are
    /// kept while the capture is under its limit. Every frame is handed in, because the zones of the next
    /// frame are the ones closed after this one.
    /// </summary>
    /// <param name="frame">The submission the frame became.</param>
    /// <param name="cpuTime">What the whole host frame cost the thread that owns it.</param>
    /// <param name="waitedForAFrameInFlight">
    /// How long of that the frame blocked at its start waiting for the oldest frame in flight to complete
    /// (<see cref="Render.FrameReport.WaitedForAFrameInFlight"/>). It is GPU time inside the CPU frame, so it
    /// is taken out before the frame is judged: a run the display or the driver paces must not read as slow
    /// CPU work, which is what the zones of a hitch are about.
    /// </param>
    /// <param name="waitedForTheWindowsNextImage">
    /// How long of that the frame blocked in its submission waiting for the window's next image
    /// (<see cref="Render.FrameReport.WaitedForTheWindowsNextImage"/>). The display's pacing, taken out for
    /// the same reason: a frame that only waited for a screen refresh is no hitch of the engine's.
    /// </param>
    internal void FrameClosed(
        long frame, TimeSpan cpuTime, TimeSpan waitedForAFrameInFlight, TimeSpan waitedForTheWindowsNextImage)
    {
        var closed = _zones.ZonesClosedOn(0);
        var worked = cpuTime - waitedForAFrameInFlight - waitedForTheWindowsNextImage;
        if (worked > this.Budget)
        {
            this.Total++;
            if (this.Captured < HitchesHeld)
            {
                KeepTheHitch(frame, worked, waitedForAFrameInFlight, closed - _closedBefore);
                this.Captured++;
            }
        }

        _closedBefore = closed;
    }

    /// <summary>
    /// Writes the capture onto <paramref name="json"/>: the budget, how many frames went over it, and every
    /// hitch held in full with its zones. Serialized outside the frame loop, as the frame report is.
    /// </summary>
    internal void WriteTo(Utf8JsonWriter json)
    {
        json.WriteStartObject();
        json.WriteNumber("budgetMilliseconds", this.Budget.TotalMilliseconds);
        json.WriteNumber("total", this.Total);
        json.WriteStartArray("captured");
        for (var hitch = 0; hitch < this.Captured; hitch++)
        {
            WriteTheHitch(json, hitch);
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private void WriteTheHitch(Utf8JsonWriter json, int hitch)
    {
        var held = _held[hitch];
        json.WriteStartObject();
        json.WriteNumber("frame", held.Frame);
        json.WriteNumber("durationMilliseconds", held.Duration.TotalMilliseconds);
        json.WriteNumber(
            "waitedForAFrameInFlightMilliseconds", held.WaitedForAFrameInFlight.TotalMilliseconds);
        json.WriteNumber("zonesOmitted", held.ZonesOmitted);
        json.WriteStartArray("zones");
        for (var zone = 0; zone < held.ZoneCount; zone++)
        {
            var open = _heldZones[(hitch * ZonesAHitch) + zone];
            json.WriteStartObject();
            json.WriteString("name", open.Name);
            json.WriteNumber("thread", open.Thread);
            json.WriteNumber("startNanoseconds", open.StartNanoseconds);
            json.WriteNumber("durationNanoseconds", open.DurationNanoseconds);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private void KeepTheHitch(long frame, TimeSpan worked, TimeSpan waited, long zonesOfTheFrame)
    {
        var holds = _zones.RecordCountOn(0);
        var kept = (int)long.Min(long.Min(zonesOfTheFrame, holds), ZonesAHitch);
        var into = this.Captured * ZonesAHitch;
        var frequency = _zones.TimestampFrequency;

        // Where in the frame a zone fell, counted from the first zone the frame opened: the frame's own
        // start is read from the clock the host times frames by and not the one the zones are in.
        var start = kept > 0 ? _zones.GetRecordOn(0, holds - kept).Start : 0;
        for (var zone = 0; zone < kept; zone++)
        {
            var record = _zones.GetRecordOn(0, holds - kept + zone);
            _heldZones[into + zone] = new HitchZone(
                record.Name,
                record.ThreadNumber,
                Nanoseconds(record.Start - start, frequency),
                Nanoseconds(record.Duration, frequency));
        }

        _held[this.Captured] = new Hitch(frame, worked, waited, kept, (int)(zonesOfTheFrame - kept));
    }

    // Timestamp units into nanoseconds, the unit every report of the engine's says a zone's times in.
    private static long Nanoseconds(long timestamps, long frequency) =>
        frequency == 0 ? 0 : timestamps * NanosecondsPerSecond / frequency;
}
