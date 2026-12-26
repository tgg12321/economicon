// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.DevTools;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The <c>devtools-inspector</c> scene: the development tools open over the drawn table of
/// <see cref="DrawnTableLoad"/> with their inspector paging a million-row store, all thirty-two of their
/// plots drawing a metric series and their profiler view showing the systems of a two-hundred-system world
/// (work/m5-inspector-profiler/goal.md, <c>Performance</c>). What a frame costs here is the table's own
/// work, the tools laying themselves out over the window, reading whatever the run has answered over the one
/// state channel, writing it into their widgets, and drawing the whole of their tree with its thirty-two
/// charts.
/// </summary>
/// <remarks>
/// <para>
/// The composition is the sample program's, as the console row's is (<see cref="ToolsOverAHost"/>): the
/// tools' pack read through the ordinary content path, their key in the host's own bindings, the tools
/// handed to the host as its interface step, and one more view that draws their tree over whatever the table
/// drew. The host runs a session of its own, because the inspector, the plots and the profiler all read
/// state queries a running world answers at a tick boundary (<see cref="StateQueries"/>) and there is
/// nothing for them to show without one.
/// </para>
/// <para>
/// <b>The table's heaviest tick.</b> The measured window holds the table's own re-sorts, which are the
/// heaviest frames it has, exactly as the drawn table's and the console's rows do: the scene is the table
/// with its heaviest tick, and the tools over it (progress.md, T3, the decision record).
/// </para>
/// </remarks>
internal sealed partial class DevToolsInspectorLoad : IDisposable
{
    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    internal const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    internal const int SceneHeight = 1_440;

    /// <summary>
    /// How tall the tools' text is drawn, in logical pixels: the size their own theme writes, which is what
    /// the sample program draws them at.
    /// </summary>
    internal const int ToolsPixelSize = 13;

    /// <summary>
    /// How many frames apart the inspector is asked for the page after the one it shows, which is a
    /// developer holding the forward button down and faster than anyone could click. A page asked on every
    /// frame would take the one state channel for the inspector alone and leave the plots nothing to poll
    /// on, which is a lighter scene and not a heavier one (progress.md, T3).
    /// </summary>
    internal const int PagesEveryFrames = 16;

    /// <summary>
    /// The ticks a second the host runs the inspected world at: its fastest, so the one state channel
    /// answers about as often as a frame runs and the tools read an answer on most frames rather than a few.
    /// </summary>
    internal const int SessionRate = 1_000;

    /// <summary>
    /// The simulation workers the host starts. One: no system of the inspected world splits its work, and
    /// what this scene measures is the frame beside that world and not the world.
    /// </summary>
    internal const int Workers = 1;

    // The font the scene draws both the table and the tools in: the benchmark font beside the binary,
    // registered first and so numbered first in the library (TextScreen.BodyFontId).
    private const int Font = 0;

    // The orders the host's own ring holds and the bytes one of them carries. Nothing here submits an order
    // - the tools' time controls are never clicked by this scene - so these are only legal sizes.
    private const int OrderCapacity = 8;
    private const int OrderPayloadBytes = 1;

    // The ticks the world keeps the times of, which is what the profiler view reads the latest, middle and
    // worst tick of each system from (WorldStateJson.WriteTheSystems).
    private const int TimedTicks = 64;

    // The widgets of the tools' pack this scene types into and clicks, which is how a developer and an agent
    // both reach the three panels (work/m5-inspector-profiler/goal.md, Done when).
    private const string InspectorQuery = "economicon.devtools:inspector-query";
    private const string InspectorOpen = "economicon.devtools:inspector-open";
    private const string InspectorForward = "economicon.devtools:inspector-forward";
    private const string InspectorPage = "economicon.devtools:inspector-page";
    private const string InspectorRows = "economicon.devtools:inspector-rows";
    private const string PlotSeries = "economicon.devtools:plot-series";
    private const string PlotAdd = "economicon.devtools:plot-add";
    private const string PlotsPlotted = "economicon.devtools:plots-plotted";
    private const string PlotsAnswer = "economicon.devtools:plots-answer";
    private const string ProfilerSystemsButton = "economicon.devtools:profiler-systems-button";
    private const string ProfilerSystems = "economicon.devtools:profiler-systems";

    // What a plot's own chart widget is declared as, the plot's number after it from 1, as the tools' own
    // screen reads them (ToolsScreen).
    private const string Plot = "economicon.devtools:plot-";

    // How much of the tools one frame may draw. Far more than the console row's: three panels of listings
    // and thirty-two line charts, where the console's largest is a transcript of two dozen lines. These are
    // a ceiling and not a measurement - a frame draws what the panels hold - and the arrays behind them are
    // taken once, before the first frame.
    private const int MostToolsQuads = 32 * 1_024;
    private const int MostToolsGlyphRuns = 4 * 1_024;
    private const int MostToolsGlyphs = 64 * 1_024;

    // The lines of the tools' plots and the points behind them: one polyline a chart, with room for a second,
    // and two points for every pixel column a chart could be wide. A chart's own reduction keeps the lowest
    // and highest point of each pixel column and drops the rest (ChartLoad), so a chart as wide as the whole
    // window is the most points one can come to and a pack may lay its plots out however it likes.
    private const int MostToolsLines = 2 * ToolsScreen.MostPlots;
    private const int MostToolsLinePoints = 2 * SceneWidth * ToolsScreen.MostPlots;

    // One page of the glyph atlas and how many pages it has: room for every character the table draws at its
    // own size and the tools at theirs, with the pages a screen of text needs.
    private const int AtlasPageSize = 1_024;
    private const int AtlasPages = 2;
    private const int AtlasPadding = 1;

    // How much glyph coverage one pass of the glyph thread may rasterize, in pixels: a screen of the tools'
    // text arrives at once, where a table cell is a handful of digits.
    private const int GlyphPixelsPerPass = 256 * 1_024;

    // Filling the atlas: the characters the table and the tools draw arrive over real frames, and the fill is
    // judged done once that many frames in a row rasterized nothing new and nothing is still on its way.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the setup may take before the scene gives up. Far above the console row's, because the
    // setup waits for the run to answer each of the thirty-two plots in turn and a frame of this scene is
    // shorter than a tick of its world.
    private const int MostSetupFrames = 4_096;

    private static readonly NamespacedId TableViewId = new("bench:devtools-inspector-table");
    private static readonly NamespacedId ToolsViewId = new("bench:devtools-inspector-tools");

    private readonly JsonLinesLog _log;
    private readonly TableLoadSize _size;
    private readonly InspectedWorld _inspected = new();
    private readonly MetricSampler _metrics = new(InspectedWorld.SampleCapacity);
    private readonly UiDrawList _toolsList = new(
        new DrawQuad[MostToolsQuads],
        new DrawGlyphRun[MostToolsGlyphRuns],
        new LaidOutGlyph[MostToolsGlyphs],
        new DrawPolyline[MostToolsLines],
        new Vector2[MostToolsLinePoints]);

    // Built in turn inside the constructor, and whatever was built released on a failure: SDL is process-wide
    // and a half-built scene would hold it for good (UiScene).
    private readonly FontLibrary _fonts = null!;
    private readonly GlyphSupply _glyphs = null!;
    private readonly TableLoad _table = null!;
    private readonly GameHost _host = null!;
    private readonly ToolsScreen _screen = null!;
    private readonly DevelopmentTools _tools = null!;
    private readonly TextWorkThread _work = null!;

    // The world the tools inspect, kept for the counts a report reads off it: how many systems it runs is
    // settled when it is built and never moves, so reading that needs no tick boundary.
    private World _world = null!;

    // Made on the frame the host first hands a renderer over, because a renderer exists only inside a view's
    // own frame, and kept from then on: a measured frame makes nothing.
    private TextDrawer? _text;
    private UiDrawer? _drawer;

    private FrameReport? _render;
    private long _frame;
    private long _framesRun;
    private long _pagesAsked;
    private long _pagesShown;
    private long _pagesRefused;

    // The page line the inspector was last seen saying, kept so that a frame can tell a page that has just
    // been answered from one that was already on show. Held by reference and compared by it: the panel makes
    // one string per answer, so a frame that reads the same string again allocates nothing.
    private string _pageOnShow = string.Empty;
    private InputRefusal _lastRefusal;
    private int _toolsQuads;
    private int _toolsGlyphs;
    private int _setupFrames;
    private long _firstPlayedTick;

    // The goal's second budget for the tools, read once in the setup and reported beside the frame times: a
    // metric series costs the same memory after a thousand ticks as after a million
    // (<see cref="MetricSeriesMemory"/>). It is read here because this is the scene the goal's two budgets
    // belong to, and it is read off a measured frame because reading it takes a million ticks of a sampler.
    private long _seriesBytesOverAShortRun = -1;
    private long _seriesBytesOverALongRun = -1;

    private DevToolsInspectorLoad(TableLoadSize size, int warmUpFrames, int measuredFrames, int sortEveryFrames)
    {
        _size = size;
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        try
        {
            var logger = _log.CreateLogger("bench:devtools-inspector");
            _fonts = new FontLibrary(TrueTypeFonts.Read, TextScreen.LargestFontBytes, logger);
            _fonts.Register(TextScreen.BodyFontId, TextScreen.ReadTheFontFile());

            // Read here and not on the glyph thread: the table lays its cells out in this face as it is built,
            // which is before the first frame wakes that thread.
            _fonts.Load();
            if (!_fonts.TryFace(Font, out var face))
            {
                throw new PlatformException("The devtools-inspector scene's font could not be read.");
            }

            _glyphs = new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, AtlasPages, AtlasPadding), _fonts, GlyphPixelsPerPass, logger);
            _table = new TableLoad(
                TimeProvider.System, size, face, warmUpFrames, measuredFrames, sortEveryFrames);
            _host = new GameHost(
                _log,
                new RendererSettings(
                    RendererSettings.DefaultFramesInFlight,
                    SpritesAFrame(size),
                    RendererSettings.DefaultUploadBytesPerFrame),
                size.AreaWidth,
                size.AreaHeight);
            _screen = ToolsOverAHost.Opened(_host, AnswerEveryLine, NoTunableIsChanged);
            _tools = new DevelopmentTools(_screen, _host, face, ToolsPixelSize);
            _work = new TextWorkThread(RunOneGlyphPass);
            StartTheFrames();
        }
        catch
        {
            Release();
            throw;
        }
    }

    /// <summary>
    /// The scene at the shape the goal's budget names: the drawn table's own 10,000 rows at 2560 by 1440,
    /// with the tools open over it and all three of their state panels at work.
    /// </summary>
    /// <param name="warmUpFrames">The frames before the measured window, as the drawn table has them.</param>
    /// <param name="measuredFrames">The measured frames, as the drawn table has them.</param>
    /// <param name="sortEveryFrames">How many frames apart the table re-sorts.</param>
    internal static DevToolsInspectorLoad Full(int warmUpFrames, int measuredFrames, int sortEveryFrames) =>
        new(TableLoadSize.Full, warmUpFrames, measuredFrames, sortEveryFrames);

    /// <summary>
    /// The same scene over a table and a window of the caller's, which is how the test suite runs it: the
    /// same world, the same store, the same thirty-two plots and the same systems through the same code. The
    /// tools lay themselves out over the whole window, so a test runs the window at the scene's own size and
    /// keeps itself short by the rows and the frames instead.
    /// </summary>
    internal static DevToolsInspectorLoad AtSize(
        int rows, int areaWidth, int areaHeight, int warmUpFrames, int measuredFrames, int sortEveryFrames) =>
        new(new TableLoadSize(rows, areaWidth, areaHeight), warmUpFrames, measuredFrames, sortEveryFrames);

    /// <summary>What happens to the table between frames: rows change and the view scrolls a row.</summary>
    internal void BeforeTick() => _table.BeforeFrame(_frame);

    /// <summary>
    /// One frame: the host pumps, the tools take its input and lay themselves out, the inspector is asked for
    /// the page after the one it shows on the frames that fall on one, whatever the run answered is read and
    /// written into the tools' widgets, the table is sorted where the frame falls on a sort, laid out and
    /// written to a draw list, and both lists are drawn.
    /// </summary>
    internal void RunTick()
    {
        // A pass fails on the thread glyphs are carried to the GPU on, where nothing above it would see the
        // failure: without this a scene whose glyphs stopped arriving would draw fewer and fewer of them and
        // still report a frame time inside its budget.
        if (_work.Failure is { } failure)
        {
            throw new InvalidOperationException(
                "The devtools-inspector scene could not carry its glyphs to the GPU.", failure);
        }

        _render = _host.NextFrame(default);
        _work.Wake();
        _frame++;
        _framesRun++;
    }

    /// <summary>
    /// One frame of the scene as a bench row times it (<see cref="FramePass"/>). The host's own report
    /// carries the publication tick its session reached; the renderer's holds the rest.
    /// </summary>
    internal Action<long> FrameTick(TimeProvider time) =>
        new FramePass(
            RunTick,
            () => FrameEvidence.Of(_render!, _host.Report.PublicationTick),
            () => _render!.CompletedFrame,
            _host.CompletedFrameTime,
            _host.WaitForFrame,
            time).Tick;

    /// <summary>Stops the glyph thread and the session, closes the host's window and shuts SDL down.</summary>
    public void Dispose() => Release();


    // What the host runs after its pump and before its bindings resolve, which is the one point of a frame on
    // the thread that draws where the tools' tree may be swapped (GameHost.InputStep). The inspector's
    // forward button is clicked here, where a click of the real pointer on it would be answered: the tools
    // have laid themselves out by then, so the click is tested against the boxes this frame draws.
    private TakenInput TakeTheFramesInput(InputState input)
    {
        var took = _tools.WhatTheToolsTook(input);
        if (!_screen.IsOpen || _frame % PagesEveryFrames != 0)
        {
            return took;
        }

        var refusal = _screen.ClickAndGiveWhatIsBound(InspectorForward, _tools.AtMilliseconds);
        if (refusal == InputRefusal.None)
        {
            _pagesAsked++;
        }
        else
        {
            _pagesRefused++;
            _lastRefusal = refusal;
        }

        return took;
    }

    // The table's own view, drawn first: a pass takes one camera per frame and the first view that draws into
    // it gives it one, so the tools' view draws into the camera set here.
    private void DrawTheTable(ViewFrame frame)
    {
        var drawer = TheDrawerOf(frame);
        _text!.StartFrame();
        frame.Renderer.UseCamera(
            RenderPass.Ui, OrthographicCamera.OverPixels(_size.AreaWidth, _size.AreaHeight));
        _table.RunFrame(_frame);
        drawer.Draw(_table.DrawList, UiScale.One, Font);
    }

    // The tools' own view, opened after the table's so that their widgets land over its rows. Refreshing is
    // where the three panels read whatever the run answered over the one state channel and ask it for the
    // next thing they want.
    private void DrawTheTools(ViewFrame frame)
    {
        if (!_screen.IsOpen)
        {
            _toolsQuads = 0;
            _toolsGlyphs = 0;
            return;
        }

        var drawer = TheDrawerOf(frame);
        _ = _screen.Refresh(_host.Tick);
        CountAPageThatHasJustArrived();
        _toolsList.StartFrame(_screen.Tree.RectangleOf(WidgetTree.Root));
        _screen.Tree.WriteDrawList(_toolsList);
        drawer.Draw(_toolsList, UiScale.One, Font);
        _toolsQuads = _toolsList.Quads.Length;
        _toolsGlyphs = _toolsList.Glyphs.Length;
    }

    // Whether the page line the inspector shows is another string from the one the frame before saw, which
    // is a page the run has just answered. Allocates nothing: the comparison is of references.
    private void CountAPageThatHasJustArrived()
    {
        var page = InspectorPageLine;
        if (ReferenceEquals(page, _pageOnShow))
        {
            return;
        }

        _pageOnShow = page;
        _pagesShown++;
    }

    // The one text drawer and interface drawer both views use, made on the first frame a renderer exists in
    // and kept from then on: a measured frame makes neither.
    private UiDrawer TheDrawerOf(ViewFrame frame)
    {
        _text ??= new TextDrawer(frame.Renderer, _glyphs);
        return _drawer ??= new UiDrawer(frame.Renderer, _text);
    }

    private void RunOneGlyphPass() => _text?.SendGlyphsToTheGpu();


    // Tolerant of what a half-built scene left unmade, as a scene holding SDL's process-wide state must be:
    // the glyph thread writes to the atlas pages' textures, so it stops before the host that owns them goes,
    // and the host goes before the log its parts write to.
    private void Release()
    {
        _work?.Dispose();
        _text?.Dispose();
        _host?.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }
}
