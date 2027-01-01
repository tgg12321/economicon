// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Mercator.Core;
using Mercator.Render;
using Mercator.Reports;

namespace Mercator.Host;

/// <summary>The last submission, updated in place. Copy values before the next pump.</summary>
public sealed class HostFrameReport
{
    internal HostFrameReport()
    {
    }

    internal List<(NamespacedId Id, long? Tick)> Shown { get; } = [];

    internal FrameReport? Render { get; set; }

    /// <summary>One-based pump count.</summary>
    public long HostFrame { get; internal set; }

    /// <summary>
    /// The tick every view on this frame showed, null where no view drew one or they showed different ticks.
    /// A screenshot answers it beside the picture, so the pixels can be tied to the state they stand for;
    /// a measurement that keeps a frame's numbers past the next pump copies this out with them.
    /// </summary>
    public long? PublicationTick
    {
        get
        {
            if (Shown.Count == 0)
            {
                return null;
            }

            var common = Shown[0].Tick;
            foreach (var view in Shown)
            {
                if (view.Tick != common)
                {
                    return null;
                }
            }

            return common;
        }
    }

    /// <summary>
    /// How many views this frame drew, which is how a picture of it names each with the publication it
    /// showed. Reading them costs nothing on the heap, so a frame path may ask.
    /// </summary>
    public int ViewsShown => Shown.Count;

    /// <summary>
    /// The boundary the state answer being shown came from, null until a frame has read one. Unlike the
    /// per-frame numbers it stays until another answer is read, because the interface goes on showing that
    /// answer while the simulation runs on: it is what ties what a tool displays to the tick it is of.
    /// </summary>
    public long? StateAnswerTick { get; internal set; }

    /// <summary>
    /// The passes of the picture this frame submitted, each with what it drew and what recording it cost the
    /// frame thread (<see cref="PassReport.CpuTimeToRecord"/>), in the order the frame ran them. Empty before
    /// the host has submitted a frame. This is what a profiler screen shows beside the systems' times, and it
    /// is always there: no capture has to be switched on for it (work/m5-inspector-profiler/goal.md,
    /// <i>Profiler view</i>).
    /// </summary>
    public ReadOnlySpan<PassReport> Passes => Render is { } render ? render.Passes : default;

    /// <summary>
    /// The frames of this run that went over the budget, each with the zones that frame was in, or null
    /// until a game arms a capture (<see cref="GameHost.CaptureHitchesOver"/>). Unlike the passes beside it
    /// this is not of one frame: it is the run's own list of slow ones, which is what a profiler screen
    /// lists and what <see cref="ToJson"/> answers an agent
    /// (work/m5-inspector-profiler/goal.md, <i>Profiler view</i>).
    /// </summary>
    public CapturedHitches? Hitches { get; internal set; }

    /// <summary>
    /// Where this frame's wall clock went, which is what the cause of a late frame is judged from
    /// (<see cref="FrameNumbers.WhyItWasLate"/>). Read on every frame, whether or not a hitch capture is
    /// armed, and at no cost on the heap.
    /// </summary>
    public FrameNumbers WhereTheFrameWent { get; internal set; }

    /// <summary>
    /// The view that took the longest of this frame's drawing, or null where no view drew. Of this frame
    /// alone, like the numbers beside it: it says which view drew longest, not that the frame was late or
    /// that the view is why (<see cref="LateFrames.LatestSlowestView"/>).
    /// </summary>
    public SlowestView? SlowestView { get; internal set; }

    /// <summary>
    /// The first picture this run drew, which stays as it was for the rest of the run: what an agent reads to
    /// see that the engine had built its one-off work before the window showed any of the game
    /// (<see cref="Mercator.Host.FirstPicture"/>). Null until a picture has been submitted.
    /// </summary>
    public FirstPicture? FirstPicture { get; internal set; }

    /// <summary>
    /// The cause of the latest late frame of this run and how many frames each cause took over the budget,
    /// or null until a game arms the counting (<see cref="GameHost.CountLateFramesOver"/>). Like the hitches
    /// beside it this is not of one frame but of the run, so a reader that keeps a frame's numbers past the
    /// next pump copies these out with them (docs/formats/late-frames.md).
    /// </summary>
    public LateFrames? LateFrames { get; internal set; }

    /// <summary>How the recording under way stood at this frame, or the last one, or null before any.</summary>
    public RecordingStatus? Recording { get; internal set; }

    /// <summary>The frame receiving a key or mouse press, null on other frames.</summary>
    public long? PumpedFrame { get; internal set; }

    /// <summary>
    /// The frame a view reported a visible response in, null without one. A response to a press is in the
    /// frame that press was pumped in; one to the pointer moving or the wheel turning is in a frame with no
    /// press at all, so this can name a frame <see cref="PumpedFrame"/> does not.
    /// </summary>
    public long? ResponseFrame { get; internal set; }

    /// <summary>Mapped orders refused because the queue was full during this frame.</summary>
    public int RefusedOrders { get; internal set; }

    /// <summary>Row values this frame's views applied from the newest publication, over every view.</summary>
    public int BindingChanges { get; internal set; }

    /// <summary>Row positions this frame's views compared against the publication, over every view.</summary>
    public int RowsCompared { get; internal set; }

    /// <summary>Visible rows this frame's views read again because their values changed, over every view.</summary>
    public int RowsRebuilt { get; internal set; }

    /// <summary>
    /// Outbound events dropped by a full buffer since the simulation started, over every type. It counts up,
    /// unlike the per-frame numbers: a frame that drops events is a frame that fell behind, and the total is
    /// what says how much a run lost.
    /// </summary>
    public long DroppedEvents { get; internal set; }

    /// <summary>
    /// What the frame's sound did, null on a host no mixer was opened on (<see cref="GameHost.OpenSound(Mercator.Audio.Mixer)"/>).
    /// Unlike the per-frame numbers above, its counts run over the whole run.
    /// </summary>
    public SoundFrame? Sound { get; internal set; }

    /// <summary>Pump to the observed GPU completion of <see cref="ResponseSubmission"/>, null until then.</summary>
    public TimeSpan? ResponseLatency { get; internal set; }

    /// <summary>The submission whose observed GPU completion ends <see cref="ResponseLatency"/>.</summary>
    public long? ResponseSubmission { get; internal set; }

    /// <summary>
    /// One view this frame drew and the publication tick it showed, counted from nothing up to
    /// <see cref="ViewsShown"/>. Unlike <see cref="PublicationTick"/> it answers views that showed different
    /// ticks apart, which is what a report of a moment records beside its picture.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">No view of this frame has that number.</exception>
    public ViewInThePicture ViewShownAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Shown.Count);
        var (id, tick) = Shown[index];
        return new ViewInThePicture(id, tick);
    }

    /// <summary>Serialize outside the frame loop. No publication is represented by null.</summary>
    public string ToJson()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteNumber("hostFrame", HostFrame);
            json.WriteNumber("refusedOrders", RefusedOrders);
            json.WriteNumber("droppedEvents", DroppedEvents);
            json.WriteNumber("bindingChanges", BindingChanges);
            json.WriteNumber("rowsCompared", RowsCompared);
            json.WriteNumber("rowsRebuilt", RowsRebuilt);
            json.WriteStartObject("publicationTicks");
            foreach (var view in Shown)
            {
                WriteFrame(json, view.Id.ToString(), view.Tick);
            }

            json.WriteEndObject();
            WriteFrame(json, "publicationTick", PublicationTick);
            WriteFrame(json, "stateAnswerTick", StateAnswerTick);
            WriteFrame(json, "pumpedFrame", PumpedFrame);
            WriteFrame(json, "responseFrame", ResponseFrame);
            WriteFrame(json, "responseSubmission", ResponseSubmission);
            if (ResponseLatency is { } latency)
            {
                json.WriteNumber("responseLatencyMilliseconds", latency.TotalMilliseconds);
            }
            else
            {
                json.WriteNull("responseLatencyMilliseconds");
            }

            WriteWhereTheFrameWent(json);
            Mercator.Host.SlowestView.WriteTo(json, "slowestView", this.SlowestView);
            Mercator.Host.FirstPicture.WriteTo(json, "firstPicture", this.FirstPicture);
            WriteTheLateFrames(json);
            WriteTheSound(json);
            WriteTheHitches(json);
            WriteTheRecording(json);
            json.WritePropertyName("render");
            json.WriteRawValue(Render?.ToJson() ?? "null");
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    // The numbers the cause of a late frame is judged from, so an agent reading the JSON sees what the
    // judgement saw and not only what it decided (docs/formats/late-frames.md). The processor time is null
    // on a platform that cannot say, which is why it is written and not left out.
    private void WriteWhereTheFrameWent(Utf8JsonWriter json)
    {
        var went = this.WhereTheFrameWent;
        json.WriteStartObject("whereTheFrameWent");
        json.WriteNumber("cpuTimeMilliseconds", went.CpuTime.TotalMilliseconds);
        json.WriteNumber(
            "waitedForAFrameInFlightMilliseconds", went.WaitedForAFrameInFlight.TotalMilliseconds);
        json.WriteNumber(
            "waitedForTheWindowsNextImageMilliseconds", went.WaitedForTheWindowsNextImage.TotalMilliseconds);
        json.WriteNumber("collectionPauseMilliseconds", went.CollectionPause.TotalMilliseconds);
        if (went.ProcessorTime is { } given)
        {
            json.WriteNumber("processorTimeMilliseconds", given.TotalMilliseconds);
        }
        else
        {
            json.WriteNull("processorTimeMilliseconds");
        }

        json.WriteEndObject();
    }

    // Null where no counting was armed, so a reader tells a run that is not judging its frames from one that
    // judged them and found none late (GameHost.CountLateFramesOver).
    private void WriteTheLateFrames(Utf8JsonWriter json)
    {
        if (this.LateFrames is not { } late)
        {
            json.WriteNull("lateFrames");
            return;
        }

        json.WritePropertyName("lateFrames");
        late.WriteTo(json);
    }

    // Null where no capture was armed, so a reader tells a run that is not watching for hitches from one
    // that watched and found none (GameHost.CaptureHitchesOver).
    private void WriteTheRecording(Utf8JsonWriter json)
    {
        if (this.Recording is not { } recording)
        {
            json.WriteNull("recording");
            return;
        }

        json.WritePropertyName("recording");
        recording.WriteTo(json);
    }

    private void WriteTheHitches(Utf8JsonWriter json)
    {
        if (this.Hitches is not { } hitches)
        {
            json.WriteNull("hitches");
            return;
        }

        json.WritePropertyName("hitches");
        hitches.WriteTo(json);
    }

    // Null for a host making no sound, so a reader tells a game with the sound off from one whose mixer
    // stood still. What the mixer itself is playing, voice by voice, is AudioStateJson's to write.
    private void WriteTheSound(Utf8JsonWriter json)
    {
        if (Sound is not { } sound)
        {
            json.WriteNull("sound");
            return;
        }

        json.WriteStartObject("sound");
        json.WriteNumber("voicesPlaying", sound.VoicesPlaying);
        json.WriteNumber("voicesRefused", sound.VoicesRefused);
        json.WriteNumber("blocksMixed", sound.BlocksMixed);
        json.WriteNumber("framesPlayed", sound.FramesPlayed);
        json.WriteNumber("framesAhead", sound.FramesAhead);
        json.WriteNumber("underruns", sound.Underruns);
        json.WriteEndObject();
    }

    private static void WriteFrame(Utf8JsonWriter json, string name, long? frame)
    {
        if (frame.HasValue)
        {
            json.WriteNumber(name, frame.Value);
        }
        else
        {
            json.WriteNull(name);
        }
    }
}
