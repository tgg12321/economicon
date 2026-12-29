// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Core.Jobs;
using Mercator.DevTools;
using Mercator.Host;
using Mercator.Persistence;
using Mercator.Render;
using Mercator.Sim;
using Mercator.UI;
using Microsoft.Extensions.Logging;

namespace Mercator.Cli;

/// <summary>
/// The <c>replay-scrub</c> scene: a jump to tick 9,000 of a 10,000-tick <c>core-load</c> recording, played
/// back on eight threads under a game host whose simulation is that playback, with the development tools'
/// scrubber panel open over it and reading the jump's progress on every frame
/// (work/m5-replay-scrubber/goal.md, <c>Performance</c>).
/// </summary>
/// <remarks>
/// <para>
/// What the row reports is every frame of its window against the 6.9 ms a game at 144 fps has and the 13.9 ms
/// no frame of a drawn scene may pass, and beside them the playback's own tick times: the jump re-simulates
/// the recording a tick at a time on its own thread, and the scene times each of those ticks from outside it
/// (<see cref="PlaybackTickTimes"/>). The recorded run's tick median is reported beside the playback's, so the
/// tenth a replayed tick may be over the run that recorded it reads straight off the row - the same pair
/// <c>engine:core-load-replay</c> takes its own ratio of, measured in the same pass over the same world and
/// the same threads, so the two numbers differ in the recording and the playback alone.
/// </para>
/// <para>
/// The composition is a game's own program's (<c>SampleScene.Run</c>): the recording written by the same
/// <see cref="ScenarioRun"/> the <c>econ run</c> verb writes one with, opened on the engine's own playback,
/// every delegate of the host's session port a member of that playback, and the tools composed over the host
/// through the same public path with their scrubber wired to the same one
/// (<see cref="ToolsOverAHost"/>). The window is hidden unless the command line asks for the visible one the
/// acceptance names, because a scene that draws runs offscreen (goal.md, <c>How to work here</c>).
/// </para>
/// </remarks>
internal sealed partial class ReplayScrubLoad : IDisposable
{
    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    internal const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    internal const int SceneHeight = 1_440;

    /// <summary>The ticks the recording the row jumps inside holds, the world's fill ticks among them.</summary>
    internal const int RecordingTicks = 10_000;

    /// <summary>The tick of that recording the row's measured jump is for.</summary>
    internal const long TickJumpedTo = 9_000;

    /// <summary>
    /// The threads the recorded run's ticks and the playback's chunks run on: the eight every <c>core-load</c>
    /// scenario of the engine's own suite measures (<see cref="EngineSuite.CoreLoadThreads"/>).
    /// </summary>
    internal const int Threads = EngineSuite.CoreLoadThreads;

    /// <summary>The frames of the row before its measured window, which is where the jump is ordered.</summary>
    internal const int Warmup = 60;

    /// <summary>
    /// The measured frames of the row. The jump it is inside re-simulates nine thousand ticks of a hundred
    /// thousand entities, which is tens of seconds; these frames are a fraction of that, so every one of them
    /// is drawn while the jump still runs and the scene faults where one was not
    /// (<see cref="Faults"/>).
    /// </summary>
    internal const int Measured = 10_240;

    /// <summary>
    /// How tall the tools' text is drawn, in logical pixels: the size their own theme writes, which is what a
    /// game's program draws them at (<see cref="DevToolsConsoleLoad.ToolsPixelSize"/>).
    /// </summary>
    internal const int PanelPixelSize = DevToolsConsoleLoad.ToolsPixelSize;

    /// <summary>
    /// The fewest of the playback's ticks a pass must have timed for its median to be a number about
    /// something. A jump of thousands of ticks beside thousands of frames times far more than this; a pass
    /// that timed fewer measured a playback that was barely running (<see cref="Faults"/>).
    /// </summary>
    internal const int FewestTicksTimed = 16;

    /// <summary>
    /// The most of the recorded run's own median the playback's tick median may be, in percent: the tenth the
    /// goal allows (work/m5-replay-scrubber/goal.md, <c>Performance</c>), which is the same limit
    /// <c>engine:core-load-replay</c> is judged by against the run that recorded it.
    /// </summary>
    internal const int ATenthOverTheRecordedRun = 110;

    // The font the panel is drawn in: the benchmark font beside the binary, registered first and so numbered
    // first in the library (TextScreen.BodyFontId).
    private const int Font = 0;

    // How much of the tools one frame may draw, as the devtools scenes size it: the scrubber panel is a
    // handful of lines and fields, well inside the console transcript's own room.
    private const int MostPanelQuads = 1_024;
    private const int MostPanelGlyphRuns = 512;
    private const int MostPanelGlyphs = 32 * 1_024;

    // One page of the glyph atlas and how many pages it has: room for every character the panel draws at its
    // own size.
    private const int AtlasPageSize = 1_024;
    private const int AtlasPages = 2;
    private const int AtlasPadding = 1;

    // How much glyph coverage one pass of the glyph thread may rasterize, in pixels: a screen of the tools'
    // text arrives at once.
    private const int GlyphPixelsPerPass = 256 * 1_024;

    // Filling the atlas: the panel's characters arrive over real frames, and the fill is judged done once
    // that many frames in a row rasterized nothing new and nothing is still on its way.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the setup may take before the scene gives up, well above what it has needed.
    private const int MostSetupFrames = 256;

    // The host's own session numbers: one order in flight at a time and a payload as large as a command of
    // the core-load worlds, which is more than a playback refusing every command ever carries
    // (ReplayScrub.RefuseACommand).
    private const int OrderCapacity = 4;
    private const int OrderPayloadBytes = CoreLoadWorlds.WorldCommandPayloadByteLimit;

    // The simulation workers the host starts. One: the playback's own ticks hand their chunks to the pool the
    // scene made of eight, and the host's simulation thread only asks the playback for its next tick.
    private const int HostWorkers = 1;

    // How many samples the playback's world keeps of each metric series it registers. Nothing here reads one;
    // a world registers its series into the sampler it is given, so there has to be one.
    private const int SamplesKept = 8;

    private static readonly NamespacedId PanelViewId = new("bench:replay-scrub-panel");

    private readonly ReplayScrubShape _shape;
    private readonly JsonLinesLog _log;
    private readonly UiDrawList _panelList = new(
        new DrawQuad[MostPanelQuads], new DrawGlyphRun[MostPanelGlyphRuns], new LaidOutGlyph[MostPanelGlyphs]);

    private readonly TickTimes _recordedTicks = new();
    private readonly List<MetricSampler> _playbackMetrics = [];

    // Built in turn inside the constructor, and whatever was built released on a failure: SDL is process-wide
    // and a half-built scene would hold it for good (DevToolsConsoleLoad has the same handshake).
    private readonly JobScheduler _jobs = null!;
    private readonly BenchRunsFolder _runs = null!;
    private readonly ScenarioRun _recordedRun = null!;
    private readonly Replay _recording = null!;
    private readonly ReplayScrub _scrub = null!;
    private readonly PlaybackTickTimes _playbackTicks = null!;
    private readonly FontLibrary _fonts = null!;
    private readonly GlyphSupply _glyphs = null!;
    private readonly GameHost _host = null!;
    private readonly ToolsScreen _screen = null!;
    private readonly DevelopmentTools _tools = null!;
    private readonly SceneWorkThread _work = null!;

    // Made on the frame the host first hands a renderer over, because a renderer exists only inside a view's
    // own frame, and kept from then on: a measured frame makes nothing.
    private TextDrawer? _text;
    private UiDrawer? _drawer;

    private FrameReport? _render;
    private long _frame;
    private long _framesRun;
    private long _framesWhileJumping;
    private long _replayBytes;
    private long _tickTheJumpReached;
    private bool _jumpOrdered;
    private bool _jumpHasStood;
    private int _panelQuads;
    private int _panelGlyphs;
    private long _frameThreadBytes;
    private long _loadingBytesAtTheJump;
    private long _glyphBytesAtTheJump;
    private long _poolBytesAtTheJump;
    private ScrubbedPlayback _lastPlayback;

    private ReplayScrubLoad(ReplayScrubShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentOutOfRangeException.ThrowIfLessThan(shape.TickJumpedTo, 1, nameof(shape));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            shape.TickJumpedTo, shape.RecordingTicks, nameof(shape));

        _shape = shape;
        _log = new JsonLinesLog(Stream.Null, WorldOfTheScene, LogLevel.Information);
        try
        {
            _catalog = this.TheCatalogOfTheShape();
            _jobs = new JobScheduler(shape.Threads);
            _runs = BenchRunsFolder.New();
            _recordedRun = this.TheRecordedRun();
            _recording = this.TheRecordingItWrote();
            _scrub = new ReplayScrub(this.ThePlaybackOf);
            _playbackTicks = new PlaybackTickTimes(() => _scrub.Tick);
            var font = TheFontAndItsGlyphs(_log);
            _fonts = font.Fonts;
            _glyphs = font.Glyphs;
            _host = this.TheHost();
            _controls = new TimeControls(_host);
            _screen = ToolsOverAHost.Opened(
                _host, NoLineIsRun, NoTunableIsChanged, _controls, this.TheScrubbing());
            _tools = new DevelopmentTools(_screen, _host, TheFaceOf(_fonts), PanelPixelSize);
            _work = new SceneWorkThread(SceneWorkThread.GlyphWork, this.RunOneGlyphPass);
            this.StartTheFrames();
        }
        catch
        {
            this.Release();
            throw;
        }
    }

    /// <summary>
    /// The scene at the shape the goal's budget names: a jump to tick 9,000 of a 10,000-tick <c>core-load</c>
    /// recording of the shipped scenario's own world, on eight threads, at 2560 by 1440.
    /// </summary>
    /// <param name="visibleWindow">Whether the scene draws into a visible window.</param>
    internal static ReplayScrubLoad Full(bool visibleWindow) =>
        new(new ReplayScrubShape
        {
            Width = SceneWidth,
            Height = SceneHeight,
            RecordingTicks = RecordingTicks,
            TickJumpedTo = TickJumpedTo,
            Threads = Threads,
            Entities = CoreLoadModule.ScenarioEntities,
            ChurnPerTick = CoreLoadModule.ScenarioChurnPerTick,
            FieldRows = CoreLoadModule.ScenarioFieldRows,
            WarmUpFrames = Warmup,
            MeasuredFrames = Measured,
            VisibleWindow = visibleWindow,
        });

    /// <summary>
    /// The same scene at a shape of the caller's, which is how the test suite runs it: the same recording
    /// written by the same run, opened on the same playback under the same host with the same panel over it,
    /// and the same jump ordered at the same frame, through the same code.
    /// </summary>
    internal static ReplayScrubLoad AtShape(ReplayScrubShape shape) => new(shape);

    /// <summary>
    /// What happens between frames: the jump is ordered on the first measured frame, where the bench times
    /// nothing, because a developer typing a tick into the panel is the developer's time and not the game's
    /// (<c>PresentationSuite.InputFrameScenario</c>).
    /// </summary>
    /// <param name="frame">The frame of the pass about to run, its warm-up frames counted.</param>
    internal void BeforeTick(long frame)
    {
        if (_jumpOrdered || frame < _shape.WarmUpFrames)
        {
            return;
        }

        _playbackTicks.TimeTheTicksFromNow();
        _loadingBytesAtTheJump = _host.BytesTheLoadingThreadsAllocated;
        _glyphBytesAtTheJump = _work.BytesAllocated;
        _poolBytesAtTheJump = _workers.Read();
        _scrub.JumpTo(_shape.TickJumpedTo);
        _jumpOrdered = true;
    }

    /// <summary>
    /// One frame of the scene as a bench row times it: the host pumps and draws what the playback published,
    /// the panel lays itself out over the window and shows where the jump stands, and the frame is observed
    /// (<see cref="FramePass"/>).
    /// </summary>
    internal Action<long> FrameTick(TimeProvider time) =>
        new FramePass(
            this.RunFrame,
            () => FrameEvidence.Of(_render!, _host.Report.PublicationTick),
            () => _render!.CompletedFrame,
            _host.CompletedFrameTime,
            _host.WaitForFrame,
            time).Tick;

    /// <summary>
    /// One frame of the scene, drawn and observed, for a caller that times it itself. A frame that was drawn
    /// while a jump was still running is counted as one, which is what the row's frame times are about.
    /// </summary>
    internal void RunFrame()
    {
        // A pass fails on the thread glyphs are carried to the GPU on, where nothing above it would see the
        // failure: without this a scene whose glyphs stopped arriving would draw fewer and fewer of them and
        // still report a frame time inside its budget.
        if (_work.Failure is { } failure)
        {
            throw new InvalidOperationException(
                "The replay-scrub scene could not carry its glyphs to the GPU.", failure);
        }

        var jumping = _scrub.Jumping;
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        _render = _host.NextFrame(default);
        _work.Wake();
        _frame++;
        _framesRun++;
        if (!jumping || !_jumpOrdered)
        {
            return;
        }

        _framesWhileJumping++;

        // Counted frame by frame rather than over the window, so what is counted is the frames themselves and
        // nothing a caller does between them. Reading the counter allocates nothing.
        _frameThreadBytes += GC.GetAllocatedBytesForCurrentThread() - bytes;
    }

    /// <inheritdoc cref="UiScene.SavePicture"/>
    internal string SavePicture(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var pixels = new byte[checked(_shape.Width * _shape.Height * OffscreenTarget.BytesPerPixel)];
        _host.ReadPixels(pixels);
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } folder)
        {
            _ = Directory.CreateDirectory(folder);
        }

        using var destination = File.Create(path);
        new PngEncoder().WriteRgba(destination, _shape.Width, _shape.Height, pixels);
        return path;
    }

    /// <summary>Stops the playback, closes the host's window and shuts SDL down.</summary>
    public void Dispose() => this.Release();

    // The playback as the panel reads it, which is what a game's own program hands the tools: the three calls
    // of the seam wired to the one playback the host's session is (ReplayScrubbing).
    private ReplayScrubbing TheScrubbing() =>
        new()
        {
            Open = TheRecordingIsAlreadyOpen,
            JumpTo = _scrub.JumpTo,
            WhereItStands = this.WhereThePlaybackStands,
        };

    // Where the playback stands, read once a frame by the panel and kept here for the report: every field is
    // published by the playback for exactly this and read without a lock, so the frame waits for nothing.
    private ScrubbedPlayback WhereThePlaybackStands()
    {
        var stop = _scrub.Stop;
        _lastPlayback = new ScrubbedPlayback
        {
            Tick = _scrub.Tick,
            LastTick = _scrub.LastTick,
            GoingTo = _scrub.GoingTo,
            Jumping = _scrub.Jumping,
            OrdersCarried = _scrub.OrdersCarried,
            TakesNoCommand = ReplayScrub.TakesNoCommand,
            Stopped = stop?.Reason,
            StoppedAt = stop?.Tick ?? ReplayScrub.BeforeTheFirstTick,
            Failure = _scrub.WhyItFailed,
        };
        return _lastPlayback;
    }
}
