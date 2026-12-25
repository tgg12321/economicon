// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using Economicon.Reports;

namespace Economicon.Host;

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
    /// What the frame's sound did, null on a host no mixer was opened on (<see cref="GameHost.OpenSound(Economicon.Audio.Mixer)"/>).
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

            WriteTheSound(json);
            json.WritePropertyName("render");
            json.WriteRawValue(Render?.ToJson() ?? "null");
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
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
