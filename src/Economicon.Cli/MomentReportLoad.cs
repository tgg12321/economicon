// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Host;
using Economicon.Persistence;
using Economicon.Render;
using Economicon.Reports;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using SampleScene.Presentation;

namespace Economicon.Cli;

/// <summary>
/// The <c>moment-report</c> scene: the sample's own scene drawn frame after frame over the representative
/// snapshot world, while the whole report flow a player's press takes runs through it - the picture selected
/// and captured, the world copied at a simulation boundary, the save and the recent log written in the
/// background, the note typed into the box and submitted, and the bundle closed with its manifest
/// (work/report-hotkey/goal.md, <c>Performance</c>).
/// </summary>
/// <remarks>
/// <para>
/// What the row reports is every frame of the pass against the 6.9 ms a game at 144 fps has and the 13.9 ms no
/// frame of a drawn scene may pass, and beside them the two latencies the goal asks for as times of their own:
/// from the press to the evidence being ready, and from the submit to the bundle being complete. The typing
/// between them is in neither, because it is the player's time and not the engine's.
/// </para>
/// <para>
/// Two reports a pass. The first is collected with nothing held, and its two latencies are the ones the row
/// reports. The second holds its save's own write on the report thread until the scene has counted the frames
/// that ran meanwhile, which is how the promise that the frames go on without waiting for background
/// completion is measured rather than asserted (work/report-hotkey/goal.md, "Held background completion").
/// </para>
/// <para>
/// The composition is the sample program's (<c>SampleScene.Run</c>): the sample's packs with the report pack
/// in the load order, the sample's look and world, its scene opened as a view of the host, the report surface
/// handed to the host as its interface step and the note box drawn over the scene
/// (<see cref="MomentsOverAHost"/>). The window is hidden unless the command line asks for the visible one the
/// acceptance names, because a scene that draws runs offscreen (goal.md, <c>How to work here</c>).
/// </para>
/// </remarks>
internal sealed partial class MomentReportLoad : IDisposable
{
    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    internal const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    internal const int SceneHeight = 1_440;

    /// <summary>The reports one pass collects: the plain one and the one whose completion is held.</summary>
    internal const int Reports = 2;

    /// <summary>The note one report's box is typed with, as a player's own note would be.</summary>
    internal const string TheNoteItTypes = "the figures stood in a row and the ground went dark";

    /// <summary>
    /// The frames the scene counts while it holds the second report's background completion. Enough that the
    /// count is evidence and not a coincidence, and few enough that the hold is milliseconds on any machine.
    /// </summary>
    internal const int FramesTheHoldWaitsFor = 64;

    /// <summary>
    /// The measured frames the row runs before its first press. They are the warmed idle report path: every
    /// one of them still asks the report surface what it took of the frame, with no request collecting and no
    /// box up, and none of them may allocate a byte (work/report-hotkey/goal.md, <c>Performance</c>). They are
    /// the only frames of a pass that measure that path: the box stands for six seconds saying where the
    /// report went (<c>NoteBox.HowLongItsLastWordStands</c>), which outlasts every frame after the last bundle.
    /// </summary>
    internal const int FramesBeforeTheFirstPress = 1_024;

    /// <summary>
    /// The bound the accepted capture promises a screenshot inside, which the picture stage of a report is
    /// held to here (work/m4-control-screenshots, <c>report-hotkey/goal.md</c>, <c>Performance</c>).
    /// </summary>
    internal static TimeSpan TheScreenshotsBound => TimeSpan.FromSeconds(1);

    /// <summary>The ticks a second the host runs the sample's session at: the sample's own speed.</summary>
    private const int Rate = 40;

    // The orders one tick of the sample's session carries and the bytes they hold, which is what the sample's
    // own program gives it.
    private const int OrderCapacity = 16;
    private const int OrderPayloadBytes = 128;

    // The simulation workers the host starts: the one the sample itself starts.
    private const int Workers = 1;

    // The most frames the setup may take before the scene gives up, well above what it has needed.
    private const int MostSetupFrames = 4_096;

    // What the picture is painted over where nothing is drawn: the sample's own background.
    private static readonly Rgba Background = new(12, 12, 12, 255);

    // The largest font file a pack beside the program may ship, and the atlas the sample's own tick digits
    // are drawn out of: the sample program's own numbers.
    private const int LargestFontBytes = 1 << 20;
    private const int SceneAtlasPageSize = 256;
    private const int SceneGlyphPixelsPerFrame = 4_096;

    private readonly MomentReportShape _shape;
    private readonly RecentLines _recentLog;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics = new(8);
    private readonly AutosaveLoadModule _grid;

    // Built in turn inside the constructor, and whatever was built released on a failure: SDL is process-wide
    // and a half-built scene would hold it for good (FrameLoad has the same handshake).
    private readonly PackSet _packs = null!;
    private readonly GameHost _host = null!;
    private readonly SceneView _view = null!;
    private readonly MomentsOverAHost _moments = null!;
    private readonly ContentFingerprint _content;

    private TextWorkThread? _work;
    private FramePass? _pass;
    private FrameReport _render = null!;
    private World _world = null!;
    private PlaySession _session = null!;
    private int _appliedRate;
    private int _setupFrames;
    private long _frame;

    private MomentReportLoad(MomentReportShape shape)
    {
        _shape = shape;
        _grid = new AutosaveLoadModule(shape.GridWidth, shape.GridHeight);

        // Room for every frame the hold waits for and three times over: a count past this would mean the hold
        // never ended, which faults.
        _heldFrameMicroseconds = new long[shape.FramesTheHoldWaitsFor * 4];
        var limits = new MomentReportLimits();
        _recentLog = limits.NewRecentLog();

        // Written to nowhere and kept in the ring, which is what the report copies its recent lines out of:
        // a report over a run that logged nothing would carry no log and say so.
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information, LogLinesPerTick, _recentLog);

        // SDL is process-wide and a half-built scene would hold it for good, so whatever was made before a
        // failure is released here rather than waiting for a caller that has no object to dispose.
        PackSet? packs = null;
        GameHost? host = null;
        MomentsOverAHost? moments = null;
        try
        {
            packs = OpenThePacks();
            host = TheHost(packs);
            var composed = this.Compose(packs, host, limits);
            _content = composed.Content;
            _view = composed.View;
            moments = composed.Moments;
        }
        catch
        {
            moments?.Dispose();
            host?.Dispose();
            packs?.Dispose();
            _metrics.Dispose();
            _log.Dispose();
            throw;
        }

        _packs = packs;
        _host = host;
        _moments = moments;
    }

    /// <summary>The scene at the shape the goal's budget names: the sample at 2560 by 1440.</summary>
    internal static MomentReportLoad Full(bool visibleWindow) =>
        new(new MomentReportShape
        {
            Width = SceneWidth,
            Height = SceneHeight,
            GridWidth = AutosaveLoadModule.ScenarioGridWidth,
            GridHeight = AutosaveLoadModule.ScenarioGridHeight,
            VisibleWindow = visibleWindow,
            ReportsFolder = TheReportsFolder("moment-report"),
        });

    /// <summary>
    /// The same scene at a shape of the caller's, which is how the test suite runs it: the same packs, the
    /// same report surface, the same two reports and the same wiring through the same code, over a grid small
    /// enough that a save of it is written in milliseconds.
    /// </summary>
    internal static MomentReportLoad AtShape(MomentReportShape shape) => new(shape);

    /// <summary>The frames the scene took to be ready to measure, before any warm-up.</summary>
    internal int SetupFrames => _setupFrames;

    /// <summary>The frames the pass has run, the setup's forgotten.</summary>
    internal long FramesRun => _frame;

    /// <inheritdoc cref="DrawnUnder.Line"/>
    internal string MeasuredUnder =>
        DrawnUnder.Line(_host.GpuBackend, _shape.Width, _shape.Height, _shape.FramesInFlight)
        + (_shape.VisibleWindow ? ", a visible window" : ", a hidden window");

    /// <summary>
    /// The bytes every thread but this one has allocated since the process began. The report's own work - the
    /// capture writing its PNG, the report thread writing the save, the log and the manifest - runs on
    /// threads whose counters no other thread can read, so what the window's background cost is read off is
    /// the process's own total less this thread's (.claude/rules/performance.md).
    /// </summary>
    internal static long BytesEveryOtherThreadAllocated =>
        GC.GetTotalAllocatedBytes(precise: false) - GC.GetAllocatedBytesForCurrentThread();

    /// <summary>
    /// One frame of the scene as a bench row times it: the session is started and the scene drawn until it
    /// stands, and the frames that follow are timed by the intervals between their completions on the GPU
    /// (<see cref="FramePass"/>).
    /// </summary>
    internal Action<long> FrameTick(TimeProvider time)
    {
        this.StartTheSession(time);
        _pass = new FramePass(
            this.Frame, this.Evidence, () => _render.CompletedFrame, _host.CompletedFrameTime, this.Drain, time);

        // Every stage of the host's own frame is then recorded inside the pass's frame zone, so a captured
        // hitch says which part of the frame was slow (Economicon.Host.FrameZones).
        _host.Profiler = _pass.Zones;
        return _pass.Tick;
    }

    /// <summary>One frame of the scene, drawn and observed, for a caller that times it itself.</summary>
    internal void RunFrame() => this.Frame();

    /// <summary>
    /// What happens between frames: the next step of the report flow, taken where the bench times nothing,
    /// because a key press, a typed note and a click are the player's and not the game's frame
    /// (<c>PresentationSuite.InputFrameScenario</c>).
    /// </summary>
    internal void BeforeTick()
    {
        _bytesBeforeTheFrame = GC.GetAllocatedBytesForCurrentThread();
        TakeTheNextStepOfTheFlow();
    }

    /// <inheritdoc cref="UiScene.SavePicture"/>
    internal string SavePicture(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var pixels = new byte[checked(_shape.Width * _shape.Height * OffscreenTarget.BytesPerPixel)];
        _host.ReadPixels(pixels);
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }

        using var destination = File.Create(path);
        new PngEncoder().WriteRgba(destination, _shape.Width, _shape.Height, pixels);
        return path;
    }

    /// <summary>Stops the flow, waits out whatever it is still holding, and releases everything.</summary>
    public void Dispose()
    {
        // The hold goes first: a pass cut short while the report thread is inside the scene's own write would
        // wait for a frame that will never be drawn.
        ReleaseTheHold();

        // The glyph thread writes to the atlas pages' textures, so it stops before anything it writes to
        // goes, and the moments' own pages belong to the host's renderer, so they go before the host.
        _work?.Dispose();
        DrawUntilTheGpuHasEverything();
        _moments?.Dispose();

        // After the requests, whose own thread is joined with them: nothing can be waiting on the hold once
        // the thread that takes a report's steps has ended.
        _letTheWriteGo.Dispose();
        _host?.Dispose();
        _packs?.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }

    // What a measured frame does: pump and draw what the session published, then observe it. The report
    // surface runs inside the host's own frame as its interface step, which is where a press is read, the
    // copy of the world taken and a finished report noticed.
    private void Frame()
    {
        var now = Stopwatch.GetTimestamp();
        _render = _host.NextFrame(Background);
        _frame++;
        CountThisFrame(now);
        TakeThePartsOfThePressFrame();
    }

    // Read straight after the frame the pass has just drawn, while the host's and the renderer's reports still
    // hold it: the pass keeps this until the GPU reports the frame finished (FrameEvidence).
    private FrameEvidence Evidence() => FrameEvidence.Of(_render, _host.Report.PublicationTick);

    // The pass ends with frames still in flight; draining them lets the last of them be measured too.
    private void Drain() => _host.WaitForFrame();

    // The copy of the world a report carries, taken on the simulation thread between two ticks: the snapshot
    // and the saved stores are copies, and the writing, compressing and file are left to the report's own
    // thread (Economicon.Host.CopyTheState).
    private StateOfTheMoment CopyTheWorld(long tick)
    {
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        var at = Stopwatch.GetTimestamp();
        var contents = new SaveContents
        {
            Snapshot = WorldSnapshot.Of(_world),
            Modules = SavedModule.AllOf(_world),
            Stores = SavedStoreVersion.AllOf(_world),
            Session = _session.StateToSave(),
            Content = _content,
        };
        _copyOfTheWorldTook = Stopwatch.GetElapsedTime(at);
        _bytesTheCopyAllocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
        return new StateOfTheMoment(tick, to => this.WriteTheSave(to, contents), NotCopied: null);
    }
}
