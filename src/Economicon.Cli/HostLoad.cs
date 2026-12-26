// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

// One session, publication and mapped order. Hold a real Update open across the pass.
// The wait is on the simulation thread alone. A paused session keeps its last publication.
internal sealed class HostLoad(int rate, int framesInFlight, bool traceFences) : IModule, ISystem, IPublicationWriter<long>, IDisposable
{
    internal const int Warmup = 128;

    // The measured frames must span at least the 50 ms the held tick has to last, and on a quiet PC the fastest
    // driver measured here costs 39 to 42 us a frame (Vulkan, RTX 3090: 1,024 frames in 40.1 to 43.1 ms,
    // work/m4-d3d12-frame-budget/progress.md, T7), which leaves 1,024 frames short of it. Doubling that puts
    // Vulkan at 80 to 86 ms and Direct3D 12 at over 100, so both clear the 50 ms with room to spare.
    /// <summary>The frames a measured pass runs, which a fence trace must keep room for.</summary>
    internal const int Measured = 2048;

    // One frame in every PressEvery is pressed, so a measured pass makes this many presses and must answer
    // every one of them: a measured press that went uncounted or was taken for a warm-up one is a fault.
    internal const int MeasuredPresses = Measured / PressEvery;

    private const int PressEvery = 16;

    // How long the held tick waits for the pass to end before it calls the pass stuck. CI draws in software, where
    // the 2,176 frames took over a minute once (28 ms each, run 51309299046), so this only ends a hang.
    private static readonly TimeSpan HeldTickGivesUpAfter = TimeSpan.FromMinutes(5);

    // The frames Start() spends filling the renderer's frame queue before the pass, so the trace covers the
    // whole pass (FillTheFrameQueue).
    private const int Startup = 64;
    private const int Workers = 2;
    private const int Width = 2560;
    private const int Height = 1440;
    private readonly JsonLinesLog _log = new(Stream.Null, 0, LogLevel.Information);
    private readonly MetricSampler _metrics = new(8);
    private readonly PublicationHandover<long> _buffer = new(3, 1);
    private readonly NamespacedId _jump = new("bench-input:jump");
    private readonly ManualResetEventSlim _entered = new();
    private readonly ManualResetEventSlim _release = new();
    private readonly PressResponses _responses = new();
    private GameHost _host = null!;
    private FramePass? _pass;
    private FenceTrace? _fences;
    private FrameReport _render = null!;
    private int _applied;
    private long _scheduled;
    private volatile bool _armed;
    private long _start;
    private long _tick;
    private int _frames;
    private long _slowStart;
    private TimeSpan _duration;

    public NamespacedId Id { get; } = new("bench:host");
    public ModuleVersion Version => new(1, 0, 0);
    public IReadOnlyList<NamespacedId> DependsOn => [];

    internal Action<long> Start(TimeProvider time)
    {
        OpenTheHost();
        _host.StartSimulation(Workers, 80, 1, jobs =>
        {
            var world = new WorldBuilder([this])
            {
                Seed = new WorldSeed(1),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, 8),
                Jobs = jobs,
                ChunkSize = 16,
                MaximumLiveEntityIds = 16,
                TimedTickCapacity = 1,
                HashTickCapacity = 64,
            }.Build();
            var publication = new Publication<long>(_buffer, this);
            _host.OpenView(Id, _buffer, () => world.Subscribe(Id, publication), () => world.Unsubscribe(Id), Draw);
            var session = OnePlayerSession.Over(world, null);
            return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow);
        });
        _host.Commands.Add(_jump, Id, writer => writer.WriteByte(1));
        HostStart.Until(() => _host.Tick > 0);
        _host.QueueSpeed(rate);
        HostStart.Until(() => _host.TryReadSpeed(out _applied, out _scheduled));
        if (rate != 0)
        {
            _armed = true;
            HostStart.Until(() => _entered.IsSet);
        }

        FillTheFrameQueue();
        _tick = _host.Tick;
        _pass = new FramePass(Frame, Evidence, () => _render.CompletedFrame, _host.CompletedFrameTime, Drain, time);

        // Every stage of the host's own frame is then recorded inside the pass's frame zone, so a captured
        // hitch says which part of the frame was slow (Economicon.Host.FrameZones).
        _host.Profiler = _pass.Zones;
        return _pass.Tick;
    }

    // Read straight after the frame the pass has just drawn, while the host's report and the renderer's still
    // hold that frame: the pass keeps this until the GPU reports the frame finished, which is many frames
    // later (FrameEvidence).
    private FrameEvidence Evidence() => FrameEvidence.Of(_render, _host.Report.PublicationTick);

    // The renderer retires a submission only once a newer frame needs its slot, so a pass whose queue is
    // still empty has submitted frames and finished none, and its report reads as a pass that took SDL and
    // drew nothing at all. The frames that fill the queue run here, beside the waits the scene already spends
    // on its session's setup and before any frame the pass counts, so no frame of the pass waits on a
    // completion of its own (progress.md, T8).
    private void FillTheFrameQueue() => HostStart.Until(() => _host.NextFrame(default).CompletedFrame > 0);

    private void OpenTheHost()
    {
        _host = new GameHost(
            _log,
            new RendererSettings(framesInFlight, 2, RendererSettings.DefaultUploadBytesPerFrame),
            Width,
            Height);
        if (traceFences)
        {
            _fences = new FenceTrace(Startup + Warmup + Measured);
            _host.Fences = _fences;
        }

        InputFrameBindings.LoadInto(_host.Bindings);
    }

    private void Frame()
    {
        var press = ++_frames % PressEvery == 0;
        if (press)
        {
            _host.Injection.PressKey(Key.Space);
        }

        if (_frames % PressEvery == 1 && _frames > 1)
        {
            _host.Injection.ReleaseKey(Key.Space);
        }

        _render = _host.NextFrame(default);
        CollectResponse();
        if (press)
        {
            if (_render.CompletedFrame == _render.SubmittedFrame)
            {
                throw new InvalidOperationException("A pressed frame waited for its own submission.");
            }

            if (_host.Report.ResponseFrame != _host.Report.HostFrame)
            {
                throw new InvalidOperationException("A pressed frame drew no response.");
            }

            _responses.Pressed(_render.SubmittedFrame, measured: _frames > Warmup);
        }

        if (_frames == Warmup)
        {
            _start = Stopwatch.GetTimestamp();
        }

        if (_frames > Warmup)
        {
            _duration = Stopwatch.GetElapsedTime(_start);
        }
    }

    // Frames are pipelined, so a press is answered some frames later, on the frame that sees its submission
    // complete. Each latency must belong to the press still outstanding, or the attribution is wrong.
    private void CollectResponse()
    {
        if (_host.Report.ResponseSubmission is not { } submission)
        {
            return;
        }

        _responses.Answered(submission, _host.Report.ResponseLatency!.Value);
    }

    // The pass ends with frames still in flight; draining them attributes the last press too.
    private void Drain()
    {
        _host.WaitForFrame();
        CollectResponse();
    }

    private void Draw(ViewFrame frame, ViewLease<long> lease)
    {
        frame.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels(Width, Height));
        var press = frame.Bindings.Action(_jump).WasPressed;
        frame.Renderer.DrawRectangle(
            RenderPass.Overlays, Vector2.Zero, new Vector2(128),
            new Rgba((byte)lease.Rows[0], press ? (byte)255 : (byte)0, 100, 255));
        if (press)
        {
            frame.Respond();
        }
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes) { }

    public void Register(ModuleBuilder builder)
    {
        var value = new NamespacedId("bench:value");
        var table = builder.AddTableStore(value, 1, typeof(long));
        var action = builder.AddAction(new ActionDeclaration<byte>(new NamespacedId("bench:set"), new SetValue(table))
        {
            Writes = [value],
        });
        builder.AddCommandType(Id, action, static (ref ByteReader reader) => reader.ReadByte("value"));
        builder.AddPublication(new PublicationDeclaration(Id, new PublishedColumn(value, 0)) { Reads = [value] });
        builder.AddSystem(new SystemDeclaration(new NamespacedId("bench:slow"), SystemPhase.Update, this));
    }

    private sealed class SetValue(TableStore store) : IAction<byte>
    {
        public ActionVerdict Validate(in SystemContext context, in byte input) => ActionVerdict.Accepted;

        public void Apply(in SystemContext context, in byte input) => store.Write<long>(0)[0] = input;
    }

    public void Run(in SystemContext context)
    {
        if (_armed)
        {
            _slowStart = Stopwatch.GetTimestamp();
            _entered.Set();
            if (!_release.Wait(HeldTickGivesUpAfter))
            {
                throw new TimeoutException("Host frames did not finish.");
            }
        }
    }

    public void Write(int column, ReadOnlySpan<long> values, Span<long> rows) => values.CopyTo(rows);

    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<long> rows) => throw new NotSupportedException();

    public void Write(ReadOnlySpan<EntityId> ids, Span<long> rows) => throw new NotSupportedException();

    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_responses.Maximum > TimeSpan.FromMilliseconds(13.9))
        {
            faults.Add("Input to GPU completion exceeded 13.9 ms.");
        }

        if (_buffer.ReaderWaits + _buffer.SimWaits != 0 || _applied != rate || _tick != _host.Tick ||
            _responses.Responses != MeasuredPresses || _responses.Presses != MeasuredPresses ||
            (rate != 0 && _duration < TimeSpan.FromMilliseconds(50)))
        {
            faults.Add("The host pass missed its publication, speed, input or slow tick requirements.");
        }

        return faults;
    }

    internal string Report()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("backend", _host.GpuBackend);
            json.WriteString("device", _host.GpuDevice);
            json.WriteString("sdlVersion", App.SdlVersion);
            json.WriteString("presentMode", "offscreen");
            json.WriteNumber("framesInFlight", framesInFlight);
            json.WriteNumber("workers", Workers);
            json.WriteNumber("requestedRate", rate);
            json.WriteNumber("appliedRate", _applied);
            json.WriteBoolean("paused", _applied == 0);
            json.WriteNumber("scheduledTick", _scheduled);
            json.WriteNumber("sessionTick", _tick);
            json.WriteNumber("slowTickMilliseconds", rate == 0 ? 0 : Stopwatch.GetElapsedTime(_slowStart).TotalMilliseconds);
            json.WriteNumber("measuredMilliseconds", _duration.TotalMilliseconds);
            json.WriteNumber("publicationWaits", _buffer.ReaderWaits);
            json.WriteNumber("simWaits", _buffer.SimWaits);
            json.WriteNumber("presses", _responses.Presses);
            json.WriteNumber("responses", _responses.Responses);
            json.WriteNumber("maximumLatencyFrame", _responses.MaximumFrame);
            json.WriteNumber("maximumLatencyMilliseconds", _responses.Maximum.TotalMilliseconds);
            WriteTheSlowestFrame(json);
            json.WritePropertyName("frame");
            json.WriteRawValue(_host.Report.ToJson());
            if (_fences is { } fences)
            {
                json.WritePropertyName("fenceTrace");
                json.WriteRawValue(fences.ToJson());
            }
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    // The measured frame that took the longest, as it was submitted rather than as the report reads now: its
    // GPU-inclusive interval, the CPU frame behind it, the renderer's own part of that, the tick it showed and
    // what it drew (goal.md, *Visibility*). A completion arrives many frames after its submission, so these
    // are the only numbers that can be read against it.
    private void WriteTheSlowestFrame(Utf8JsonWriter json)
    {
        json.WriteNumber("measuredCompletions", _pass?.Completions ?? 0);

        // What the judged statistics took out of those frames: the nightly judges the CPU frame less the wait
        // a frame in flight put in it, so a reader can see how much of the window was that wait (goal.md,
        // nightly CPU statistics, and *Visibility*).
        json.WriteNumber(
            "waitedForFramesInFlightMilliseconds",
            (_pass?.WaitedForFramesInFlight ?? TimeSpan.Zero).TotalMilliseconds);
        json.WriteStartObject("slowestCompletedFrame");
        var slowest = _pass?.Slowest ?? default;
        json.WriteNumber("submittedFrame", slowest.SubmittedFrame);
        if (slowest.ShownTick is { } tick)
        {
            json.WriteNumber("shownTick", tick);
        }
        else
        {
            json.WriteNull("shownTick");
        }

        json.WriteNumber("frameTimeMilliseconds", (_pass?.SlowestFrameTime ?? TimeSpan.Zero).TotalMilliseconds);
        json.WriteNumber("cpuFrameTimeMilliseconds", slowest.CpuFrameTime.TotalMilliseconds);
        json.WriteNumber("cpuTimeToSubmitMilliseconds", slowest.CpuTimeToSubmit.TotalMilliseconds);
        json.WriteNumber("drawCalls", slowest.DrawCalls);
        json.WriteNumber("spritesDrawn", slowest.SpritesDrawn);
        json.WriteNumber("meshInstancesDrawn", slowest.MeshInstancesDrawn);
        json.WriteEndObject();
    }

    public void Dispose()
    {
        _release.Set();
        _host?.Dispose();
        _entered.Dispose();
        _release.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }
}
