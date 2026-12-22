// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Economicon.Render;

/// <summary>
/// Where each frame's time went between the frame thread starting it and the engine seeing the GPU finish it:
/// how long SDL took to hand out a command buffer, how long the frame took to record into it, how long the
/// hand-over itself took, how long the GPU then ran, and how much later the fence watcher saw what the frame
/// thread could already see. The record span is split again across the frame's own queueing and clears, its
/// texture and mesh uploads, its sprite records and its four passes, and the passes again across beginning
/// them and the draws inside them. A temporary diagnostic for the
/// Direct3D 12 frame budget: give a renderer one through <see cref="Renderer.Fences"/> and read
/// <see cref="ToJson"/> once the run is over. Stamping a frame writes nine timestamps and two durations into arrays the trace
/// already holds and allocates nothing; frames past the room it was given are not kept.
/// </summary>
public sealed class FenceTrace
{
    // Only the frame thread stamps a trace: it takes the watcher's timestamp from the slot as it retires the
    // frame, so the two threads still meet nowhere but the gate.
    private readonly long[] _begun;
    private readonly long[] _acquired;
    private readonly long[] _queued;
    private readonly long[] _uploaded;
    private readonly long[] _drawn;
    private readonly long[] _beginning;
    private readonly long[] _drawing;
    private readonly long[] _binding;
    private readonly long[] _drawCalls;
    private readonly long[] _primitives;
    private readonly long[] _recorded;
    private readonly long[] _submitted;
    private readonly long[] _polled;
    private readonly long[] _finished;

    /// <summary>A trace with room for a run of this many frames.</summary>
    /// <param name="frames">How many frames to keep, counted from the renderer's first frame.</param>
    public FenceTrace(int frames)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(frames, 1);
        _begun = new long[frames];
        _acquired = new long[frames];
        _queued = new long[frames];
        _uploaded = new long[frames];
        _drawn = new long[frames];
        _beginning = new long[frames];
        _drawing = new long[frames];
        _binding = new long[frames];
        _drawCalls = new long[frames];
        _primitives = new long[frames];
        _recorded = new long[frames];
        _submitted = new long[frames];
        _polled = new long[frames];
        _finished = new long[frames];
    }

    /// <summary>How many frames to keep, counted from the renderer's first frame.</summary>
    public int Capacity => _begun.Length;

    /// <summary>Frames handed over so far, at most <see cref="Capacity"/>.</summary>
    public int Stamped { get; private set; }

    /// <summary>
    /// Where the frame thread was inside the record span: when it finished queueing the frame's own draws and
    /// the clear passes the frame began with, when the frame's textures and meshes were recorded, and when the
    /// frame's sprite records were. The four passes run from there to the hand-over, and of that span
    /// <paramref name="beginning"/> and <paramref name="drawing"/> are the ticks spent beginning the passes
    /// and recording the draws inside them; what is left is spent ending them.
    /// </summary>
    internal void Recording(
        long frame, long queued, long uploaded, long drawn, long beginning, long drawing,
        (long Bind, long DrawCalls, long Primitives) draws)
    {
        if (!Keeps(frame))
        {
            return;
        }

        var index = (int)(frame - 1);
        _queued[index] = queued;
        _uploaded[index] = uploaded;
        _drawn[index] = drawn;
        _beginning[index] = beginning;
        _drawing[index] = drawing;
        _binding[index] = draws.Bind;
        _drawCalls[index] = draws.DrawCalls;
        _primitives[index] = draws.Primitives;
    }

    internal void Submitted(long frame, long begun, long acquired, long recorded, long submitted)
    {
        if (!Keeps(frame))
        {
            return;
        }

        var index = (int)(frame - 1);
        _begun[index] = begun;
        _acquired[index] = acquired;
        _recorded[index] = recorded;
        _submitted[index] = submitted;
        Stamped = index + 1;
    }

    /// <summary>
    /// The first moment the frame thread itself saw this frame finished, whether by querying the fence or by
    /// retiring a frame the watcher had already observed. Later sightings of the same frame are not kept.
    /// </summary>
    internal void Polled(long frame, long polled)
    {
        if (Keeps(frame) && _polled[frame - 1] == 0)
        {
            _polled[frame - 1] = polled;
        }
    }

    /// <summary>The fence watcher's timestamp for this frame, as the frame thread retires it.</summary>
    internal void Finished(long frame, long finished)
    {
        if (Keeps(frame))
        {
            _finished[frame - 1] = finished;
        }
    }

    private bool Keeps(long frame) => frame >= 1 && frame <= _begun.Length;

    /// <summary>
    /// Every frame kept, in order, as one JSON object. The times a frame reports are milliseconds: where it
    /// started and where the GPU finished it, both measured from the first frame's start, then the frame's
    /// own four spans. A frame the frame thread never polled itself reports no execution or observation span.
    /// </summary>
    public string ToJson()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteNumber("capacity", Capacity);
            json.WriteNumber("stamped", Stamped);
            json.WriteStartArray("frames");
            for (var index = 0; index < Stamped; index++)
            {
                WriteFrame(json, index);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    private void WriteFrame(Utf8JsonWriter json, int index)
    {
        json.WriteStartObject();
        json.WriteNumber("frame", index + 1);
        json.WriteNumber("startMilliseconds", Span(_begun[0], _begun[index]));
        json.WriteNumber("acquireMilliseconds", Span(_begun[index], _acquired[index]));
        json.WriteNumber("recordMilliseconds", Span(_acquired[index], _recorded[index]));
        json.WriteNumber("queueMilliseconds", Span(_acquired[index], _queued[index]));
        json.WriteNumber("uploadMilliseconds", Span(_queued[index], _uploaded[index]));
        json.WriteNumber("spriteMilliseconds", Span(_uploaded[index], _drawn[index]));
        json.WriteNumber("passMilliseconds", Span(_drawn[index], _recorded[index]));
        json.WriteNumber("passBeginMilliseconds", Milliseconds(_beginning[index]));
        json.WriteNumber("passDrawMilliseconds", Milliseconds(_drawing[index]));
        json.WriteNumber("bindMilliseconds", Milliseconds(_binding[index]));
        json.WriteNumber("drawCallMilliseconds", Milliseconds(_drawCalls[index]));
        json.WriteNumber("primitiveMilliseconds", Milliseconds(_primitives[index]));
        json.WriteNumber("submitMilliseconds", Span(_recorded[index], _submitted[index]));
        WriteSpan(json, "executeMilliseconds", _submitted[index], _polled[index]);
        WriteSpan(json, "observeMilliseconds", _polled[index], _finished[index]);
        WriteSpan(json, "completeMilliseconds", _begun[0], _finished[index]);
        json.WriteEndObject();
    }

    // A timestamp of zero is a stamp that was never taken, which no span can be measured from or to.
    private static void WriteSpan(Utf8JsonWriter json, string name, long from, long to)
    {
        if (from == 0 || to == 0)
        {
            json.WriteNull(name);
        }
        else
        {
            json.WriteNumber(name, Span(from, to));
        }
    }

    private static double Milliseconds(long ticks) => Stopwatch.GetElapsedTime(0, ticks).TotalMilliseconds;

    // Signed: the watcher sometimes sees a fence before the frame thread's own query does.
    private static double Span(long from, long to) =>
        to >= from
            ? Stopwatch.GetElapsedTime(from, to).TotalMilliseconds
            : -Stopwatch.GetElapsedTime(to, from).TotalMilliseconds;
}
