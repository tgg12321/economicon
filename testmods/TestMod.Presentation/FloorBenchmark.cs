// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Mercator.Core;
using Mercator.Core.Jobs;
using Mercator.Host;
using Mercator.Render;
using Mercator.Sim;
using Microsoft.Extensions.Logging;

namespace TestMod.Presentation;

/// <summary>
/// The stand-in mod's drawn benchmark scenario, <c>testmod:floor-frame</c>: a frame that draws the mod's own
/// workshop floor, cell by cell, from the publication the mod's simulation side writes, through the engine's
/// public host and renderer at the size a game runs at. It is declared through
/// <see cref="BenchmarkScenario"/> alone, as the mod's tick scenarios are
/// (<see cref="PricingBenchmark"/>), and handed to <c>econ bench</c> in-process until the mod loader exists
/// (M6): nothing in the engine names this mod. It keeps what the latest pass made, so nothing a pass made
/// outlives it.
/// </summary>
/// <remarks>
/// The scene's times are the frame's own CPU time, which the measurement takes around the tick. The interval
/// between GPU completions - the frame time the engine's own drawn scenes are measured by - is built by the
/// engine for the scenes it declares, so this scene reports its measured times as CPU time and never lets a
/// reader take them for that interval (work/m4-frame-bench/goal.md, <c>Visibility</c>).
/// </remarks>
public sealed class FloorBenchmark : IDisposable
{
    /// <summary>The scene's name, in the mod's own pack: the suite <c>econ bench</c> runs it under.</summary>
    public const string ScenarioName = "testmod:floor-frame";

    /// <summary>The frame's width in pixels: the size the epic measures every drawn scene at.</summary>
    public const int FrameWidth = 2560;

    /// <summary>The frame's height in pixels.</summary>
    public const int FrameHeight = 1440;

    /// <summary>The bytes a picture of one frame fills, which is what <see cref="ReadTheLastPicture"/> wants.</summary>
    public const int PictureBytes = FrameWidth * FrameHeight * 4;

    /// <summary>The cells of the mod's floor, which is what every frame of the scene draws.</summary>
    public const int Cells = FloorModule.Width * FloorModule.Height;

    /// <summary>The ticks a second the host runs the mod's world at: the fastest speed it allows.</summary>
    public const int TicksPerSecond = 40;

    // The frames a pass draws before the measured ones, and the measured ones themselves: the counts the
    // engine's own drawn scenes use, for their reasons - something of SDL's or the runtime's is paid once
    // between the 64th and the 512th frame, and the epic asks 10,000 measured frames of every drawn scene,
    // rounded up to a whole power of two (work/m4-frame-bench/goal.md, *Done when*, item 1).
    private const int WarmUpFrames = 512;
    private const int MeasuredFrames = 10_240;

    // The epic's frame: a game at 144 fps has 6.9 ms and no frame may take over twice it
    // (goal.md, *Performance*; design section 9). Test data for a stand-in mod rather than a budget anyone
    // approved, and the same figures the engine's own drawn scenes state, so a reader of two rows of one
    // report compares like with like.
    // A property and not a static field, as every constant of this assembly is: a presentation assembly holds
    // no static state of its own (PresentationArchitectureTests).
    private static TickBudget Budget => new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    // What the frame is painted over where the mod draws nothing: the floor's cells are the mod's own
    // contribution to the picture and not the whole of it.
    private static Rgba Background => new(0, 0, 0, 255);

    // Long enough for a session to start and a texel to reach any GPU the engine runs on, short enough that a
    // scene which will never reach its state fails the run rather than hanging it.
    private const int SetupWaitMilliseconds = 10_000;

    // The view the renderer's own texel for filled rectangles is carried to the GPU through, before the floor
    // is drawn: a rectangle drawn before that texel arrives is skipped, so a scene that measures what it
    // draws starts once one has really appeared.
    private static NamespacedId TexelView => new("testmod:floor-texel");

    private readonly JsonLinesLog _log = new(Stream.Null, world: 1, LogLevel.Information);
    private readonly MetricSampler _metrics = new(capacity: 8);

    private GameHost? _host;
    private FloorView? _view;
    private FrameReport? _lastFrame;
    private int _frames;
    private int _measuredFramesWithNoPublishedTick;
    private int _measuredFramesShortOfTheFloor;
    private long _firstMeasuredShownTick = -1;
    private long _lastShownTick = -1;

    /// <summary>
    /// The measured and warm-up frames the latest pass has drawn; none before it started, and none of the
    /// frames its setup drew to carry a texel and reach its first publication.
    /// </summary>
    public int Frames => _frames;

    /// <summary>
    /// The tick of the mod's floor the latest frame drew, or -1 before a frame drew one: the publication the
    /// frame read, which says the picture came from the simulation and not from a fixture.
    /// </summary>
    public long LastShownTick => _lastShownTick;

    /// <summary>
    /// The cells of the floor the latest frame really drew, which is <see cref="Cells"/> once the floor is
    /// being published; none before a frame has drawn.
    /// </summary>
    public int CellsDrawnLastFrame => _lastFrame?.SpritesDrawn ?? 0;

    /// <summary>The mod's scenario; nothing runs - no window, no device, no world - until it starts.</summary>
    public BenchmarkScenario Scenario() => new(ScenarioName, WarmUpFrames, MeasuredFrames, Budget, Start)
    {
        // What the frames drew and what they drew it from, beside the times: the mod's own drawing
        // information, which the report carries nested under the scene (goal.md, *Visibility*).
        LastTickJson = Report,

        // What only the scene can check: that every measured frame drew the whole floor from a published
        // tick, and that the floor went on publishing new ticks while they drew.
        Faults = Faults,

        // What its baseline is stored under beside the machine, which a mod declares through the same
        // property the engine's own scenes do: a run on another backend, at another size or at another queue
        // depth measured different work and is not read against this one's history.
        MeasuredUnder = MeasuredUnder,

        // A few cells take around 50 microseconds, which the rest of the machine moves by more than a
        // slowdown would, so an acceptance holds the scene to its budget and not to its baseline.
        TimesTooSmallToJudgeAgainstABaseline = true,
    };

    /// <summary>
    /// Waits for the frames still on the GPU and reads the picture of the last one back, so a caller can see
    /// what the mod's cells really came out as.
    /// </summary>
    /// <param name="picture">Room for <see cref="PictureBytes"/> bytes, four to a pixel, row by row.</param>
    /// <exception cref="InvalidOperationException">No pass has started, so there is no picture.</exception>
    public void ReadTheLastPicture(Span<byte> picture)
    {
        if (_host is not { } host)
        {
            throw new InvalidOperationException(
                "The mod's floor benchmark has drawn no frame yet, so it has no picture to read.");
        }

        host.WaitForFrame();
        host.ReadPixels(picture);
    }

    /// <summary>Closes the window and GPU device of the latest pass and shuts SDL down.</summary>
    public void Dispose()
    {
        ReleaseTheLatestPass();
        _metrics.Dispose();
        _log.Dispose();
    }

    // A pass of its own for every start, as the mod's tick scenarios have: the host, the world, the view and
    // every count below are this pass's alone. The pass before it is shut down first, because one App owns
    // SDL's process-wide state and only one may exist at a time; the last pass goes on dispose. The clock the
    // scenario is handed goes unread: the frame reads no clock of its own, so the only clock over this scene
    // is the measurement's own, which is what makes its times the frame's CPU time.
    private Action<long> Start(TimeProvider time)
    {
        ReleaseTheLatestPass();

        var host = new GameHost(
            _log,
            new RendererSettings(
                RendererSettings.DefaultFramesInFlight,
                SpritesPerFrame: Cells,
                RendererSettings.DefaultUploadBytesPerFrame)
            {
                SamplesPerPixel = 1,
            },
            FrameWidth,
            FrameHeight);
        _host = host;
        CarryTheRectangleTexelToTheGpu(host);

        var view = new FloorView(PublicationHandover<FloorCell>.MinimumBufferCount);
        _view = view;
        host.StartSimulation(workers: 1, capacity: 80, payloadBytes: 1, jobs =>
        {
            var world = TheModsWorld(jobs);
            view.Open(host, world);
            return new SessionPort(
                () =>
                {
                    world.Advance();
                    return true;
                },
                TakesNoOrder,
                () => world.Tick,
                world.StateHashNow);
        });
        Until(() => host.Tick > 0);
        host.QueueSpeed(TicksPerSecond);
        Until(() => host.TryReadSpeed(out _, out _));

        // The first frame of the pass then draws the floor from a publication, rather than an empty one: the
        // scene's own promise is that every measured frame drew one (Faults).
        Until(() => DrawOneFrame(host).SpritesDrawn >= Cells && host.Report.PublicationTick is not null);
        return RunFrame;
    }

    // The mod's floor alone, built the way any host builds a world, on the host's own scheduler.
    private World TheModsWorld(JobScheduler jobs) =>
        new WorldBuilder([new FloorModule()])
        {
            Seed = new WorldSeed(7),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 8),
            Jobs = jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();

    // The floor publishes warmth and registers no command type, so nothing ever asks the session to carry an
    // order and this is never called; it answers with no tick if anything ever did.
    private static long TakesNoOrder(int slot, NamespacedId type, ReadOnlySpan<byte> payload) => -1;

    // One measured frame: pump, draw the floor from the publication the host hands the view, submit. Reads
    // counters and the reports the host and the renderer already hold, so a frame allocates nothing.
    private void RunFrame(long frame)
    {
        var host = _host!;
        var report = DrawOneFrame(host);
        _frames++;

        // The tick the frame drew, whether it is a warm-up frame or a measured one: it is the latest frame's
        // publication either way, and what the measured window promises is judged on the counts below.
        var shown = host.Report.PublicationTick;
        if (shown is { } drawnTick)
        {
            _lastShownTick = drawnTick;
        }

        if (frame < WarmUpFrames)
        {
            return;
        }

        if (report.SpritesDrawn < Cells)
        {
            _measuredFramesShortOfTheFloor++;
        }

        if (shown is not { } tick)
        {
            _measuredFramesWithNoPublishedTick++;
            return;
        }

        if (_firstMeasuredShownTick < 0)
        {
            _firstMeasuredShownTick = tick;
        }
    }

    private FrameReport DrawOneFrame(GameHost host)
    {
        var report = host.NextFrame(Background);
        _lastFrame = report;
        return report;
    }

    // The renderer carries its texel for filled rectangles to the GPU over a frame of its own, and a
    // rectangle drawn before it arrives is skipped, so the floor is measured only once one has appeared.
    private static void CarryTheRectangleTexelToTheGpu(GameHost host)
    {
        var (width, height) = host.Size;
        host.OpenView(TexelView, frame =>
        {
            frame.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels(width, height));
            frame.Renderer.DrawRectangle(
                RenderPass.Overlays, Vector2.Zero, Vector2.One, new Rgba(255, 255, 255, 255));
        });
        Until(() => host.NextFrame(Background).SpritesDrawn > 0);
        host.CloseView(TexelView);
    }

    private static void Until(Func<bool> done)
    {
        if (!SpinWait.SpinUntil(done, SetupWaitMilliseconds))
        {
            throw new TimeoutException(
                "The mod's floor benchmark could not bring its host to the state its first frame needs.");
        }
    }

    private void ReleaseTheLatestPass()
    {
        _host?.Dispose();
        _host = null;
        _view = null;
        _lastFrame = null;
        _frames = 0;
        _measuredFramesWithNoPublishedTick = 0;
        _measuredFramesShortOfTheFloor = 0;
        _firstMeasuredShownTick = -1;
        _lastShownTick = -1;
    }

    // The backend the frames were really drawn on, with the frame's size and the queue depth it ran at. Read
    // after the pass, because the backend is the device's own answer: a pass that never started says so,
    // rather than naming a backend nothing drew on.
    private string MeasuredUnder() =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{_host?.GpuBackend ?? "no pass"}, {FrameWidth}x{FrameHeight}, "
            + $"{RendererSettings.DefaultFramesInFlight} frames in flight");

    private List<string> Faults()
    {
        var faults = new List<string>();
        if (_measuredFramesWithNoPublishedTick != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_measuredFramesWithNoPublishedTick} measured frames drew no published tick of the floor."));
        }

        if (_measuredFramesShortOfTheFloor != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_measuredFramesShortOfTheFloor} measured frames drew fewer than the floor's {Cells} cells."));
        }

        if (_lastShownTick <= _firstMeasuredShownTick)
        {
            faults.Add(FormattableString.Invariant(
                $"The floor published no tick past {_firstMeasuredShownTick} while the measured frames drew, so every frame drew one publication over and over."));
        }

        if (_view is { } view && view.Handover.ReaderWaits + view.Handover.SimWaits != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"The frame waited {view.Handover.ReaderWaits} times and the simulation {view.Handover.SimWaits} times to hand the floor over, and a frame never waits for the simulation."));
        }

        return faults;
    }

    // What the last frame of the pass drew, as one JSON object: the scene's own drawing information, read
    // once after the pass, so nothing it does is measured.
    private string Report()
    {
        if (_host is not { } host || _lastFrame is not { } frame)
        {
            return "null";
        }

        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("backend", host.GpuBackend);
            json.WriteString("device", host.GpuDevice);
            json.WriteNumber("width", FrameWidth);
            json.WriteNumber("height", FrameHeight);
            json.WriteNumber("cells", Cells);
            json.WriteNumber("cellsDrawn", frame.SpritesDrawn);
            json.WriteNumber("framesDrawn", _frames);
            json.WriteNumber("firstMeasuredShownTick", _firstMeasuredShownTick);
            json.WriteNumber("lastShownTick", _lastShownTick);
            json.WriteNumber("publicationWaits", (_view?.Handover.ReaderWaits ?? 0) + (_view?.Handover.SimWaits ?? 0));
            json.WriteString(
                "measuredFrameTime",
                "CPU frame: the interval between GPU completions is the engine's own measurement of its own "
                + "scenes and is not inferred from this.");
            json.WritePropertyName("frame");
            json.WriteRawValue(frame.ToJson());
            json.WritePropertyName("host");
            json.WriteRawValue(host.Report.ToJson());
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }
}
