// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.DevTools;
using Mercator.Host;
using Mercator.Platform;
using Mercator.Render;
using Mercator.UI;
using Microsoft.Extensions.Logging;

namespace Mercator.Cli;

/// <summary>
/// The <c>devtools-console</c> scene: the drawn table of <see cref="DrawnTableLoad"/> with the engine's
/// development tools composed over it the way a game's own program composes them, and - on the row that has
/// them open - one line of their console run on every frame
/// (work/m5-devtools-console/goal.md, <c>Performance</c>). What a frame costs here is the table's own work,
/// the tools laying themselves out over the window, the console line, writing their draw list and drawing
/// both lists, which is what a developer with the tools open pays.
/// </summary>
/// <remarks>
/// The composition is the sample program's (<c>SampleScene.Run.DevelopmentToolsOverTheScene</c>): the tools'
/// pack read through the ordinary content path, the key they open on loaded into the host's own bindings, the
/// tools handed to the host as its interface step, and one more view that draws their widget tree over
/// whatever the table drew. It runs on a host rather than on <see cref="UiScene"/> because the tools read the
/// host's own frame report and queue its time and state commands, and SDL allows one app in a process at a
/// time.
/// <para>
/// The closed row is the same scene with the tools never opened: every frame still asks them whether their
/// key was pressed, and nothing of theirs is laid out, run or drawn. The difference between the two rows'
/// medians is what opening them costs.
/// </para>
/// </remarks>
internal sealed partial class DevToolsConsoleLoad : IDisposable
{
    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    internal const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    internal const int SceneHeight = 1_440;

    /// <summary>The console lines a frame of the open row runs, which the goal states as one.</summary>
    internal const int LinesAFrame = 1;

    /// <summary>
    /// How tall the tools' text is drawn, in logical pixels: the size their own theme writes, which is what
    /// the sample program draws them at.
    /// </summary>
    internal const int ToolsPixelSize = 13;

    /// <summary>The one line this scene's console runs, typed into the console's entry once and run every frame.</summary>
    internal const string TheLineItRuns = "frames";

    /// <summary>What this scene's console answers that line with, which the transcript then shows.</summary>
    internal const string TheAnswerToTheLine = "the bench console answers every line it is given.";

    // The font the scene draws both the table and the tools in: the benchmark font beside the binary,
    // registered first and so numbered first in the library (TextScreen.BodyFontId).
    private const int Font = 0;

    // The widgets of the tools' pack a frame types into and clicks, which is the console as a developer and
    // an agent both reach it (work/m5-devtools-console/goal.md, Done when).
    private const string ConsoleEntry = "mercator.devtools:console-entry";
    private const string ConsoleRunButton = "mercator.devtools:console-run";

    // How much of the tools one frame may draw, as the sample program sizes it: the console's transcript is
    // the largest of it, two dozen lines of up to the characters a typed line holds.
    private const int MostToolsQuads = 1_024;
    private const int MostToolsGlyphRuns = 512;
    private const int MostToolsGlyphs = 32 * 1_024;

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

    // The most frames the setup may take before the scene gives up, well above what it has needed: a scene
    // whose glyphs never settle would otherwise warm up for ever.
    private const int MostSetupFrames = 256;

    // The console's transcript holds two dozen lines and a run adds one, so the setup runs more frames than
    // fill it: until it is full every frame shows a longer transcript than the one before, which is not the
    // steady state the budget is a promise about. Once it is full, each run pushes the oldest line out and
    // every frame lays out and draws the same text as the last.
    private const int FramesThatFillTheTranscript = 64;

    private static readonly NamespacedId TableViewId = new("bench:devtools-console-table");
    private static readonly NamespacedId ToolsViewId = new("bench:devtools-console-tools");

    private readonly JsonLinesLog _log;
    private readonly TableLoadSize _size;
    private readonly UiDrawList _toolsList = new(
        new DrawQuad[MostToolsQuads], new DrawGlyphRun[MostToolsGlyphRuns], new LaidOutGlyph[MostToolsGlyphs]);

    // Built in turn inside the constructor, and whatever was built released on a failure: SDL is process-wide
    // and a half-built scene would hold it for good (UiScene).
    private readonly FontLibrary _fonts = null!;
    private readonly GlyphSupply _glyphs = null!;
    private readonly TableLoad _table = null!;
    private readonly GameHost _host = null!;
    private readonly ToolsScreen _screen = null!;
    private readonly DevelopmentTools _tools = null!;
    private readonly SceneWorkThread _work = null!;
    private readonly LaidOutGlyph[] _everyCharacter = null!;

    // Made on the frame the host first hands a renderer over, because a renderer exists only inside a view's
    // own frame, and kept from then on: a measured frame makes nothing.
    private TextDrawer? _text;
    private UiDrawer? _drawer;

    private FrameReport? _render;
    private long _frame;
    private bool _drawsEveryCharacter;
    private long _framesRun;
    private long _glyphsAtTheStart;
    private long _linesRun;
    private long _linesRefused;
    private InputRefusal _lastRefusal;
    private int _toolsQuads;
    private int _toolsGlyphs;

    private DevToolsConsoleLoad(
        bool toolsOpen, TableLoadSize size, int warmUpFrames, int measuredFrames, int sortEveryFrames)
    {
        _size = size;
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        try
        {
            var logger = _log.CreateLogger("bench:devtools-console");
            _fonts = new FontLibrary(TrueTypeFonts.Read, TextScreen.LargestFontBytes, logger);
            _fonts.Register(TextScreen.BodyFontId, TextScreen.ReadTheFontFile());

            // Read here and not on the glyph thread: the table lays its cells out in this face as it is built,
            // which is before the first frame wakes that thread.
            _fonts.Load();
            if (!_fonts.TryFace(Font, out var face))
            {
                throw new PlatformException("The devtools-console scene's font could not be read.");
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
            _screen = ToolsOverAHost.Opened(_host, TheConsole(), NoTunableIsChanged);
            _tools = new DevelopmentTools(_screen, _host, face, ToolsPixelSize);
            _everyCharacter = EveryCharacterOf(face);
            _work = new SceneWorkThread(SceneWorkThread.GlyphWork, RunOneGlyphPass);
            StartTheFrames(toolsOpen);
        }
        catch
        {
            Release();
            throw;
        }
    }

    /// <summary>
    /// The scene at the shape the goal's budget names: the drawn table's own 10,000 rows at 2560 by 1440,
    /// with the tools open or closed over it.
    /// </summary>
    /// <param name="toolsOpen">Whether the tools are open over the table and running a line every frame.</param>
    /// <param name="warmUpFrames">The frames before the measured window, as the drawn table has them.</param>
    /// <param name="measuredFrames">The measured frames, as the drawn table has them.</param>
    /// <param name="sortEveryFrames">How many frames apart the table re-sorts.</param>
    internal static DevToolsConsoleLoad Full(
        bool toolsOpen, int warmUpFrames, int measuredFrames, int sortEveryFrames) =>
        new(toolsOpen, TableLoadSize.Full, warmUpFrames, measuredFrames, sortEveryFrames);

    /// <summary>
    /// The same scene over a table and a window of the caller's, which is how the test suite runs it: the same
    /// table changing, scrolling and re-sorting, the same tools out of the same pack and the same line run
    /// every frame, through the same code. The tools lay themselves out over the whole window, so a test runs
    /// the window at the scene's own size and keeps itself short by the rows and the frames instead.
    /// </summary>
    internal static DevToolsConsoleLoad AtSize(
        bool toolsOpen,
        int rows,
        int areaWidth,
        int areaHeight,
        int warmUpFrames,
        int measuredFrames,
        int sortEveryFrames) =>
        new(
            toolsOpen,
            new TableLoadSize(rows, areaWidth, areaHeight),
            warmUpFrames,
            measuredFrames,
            sortEveryFrames);

    /// <summary>What happens to the table between frames: rows change and the view scrolls a row.</summary>
    internal void BeforeTick() => _table.BeforeFrame(_frame);

    /// <summary>
    /// One frame: the host pumps, the tools take its input and lay themselves out, the console line standing
    /// in their entry is run, the table is sorted where the frame falls on a sort, laid out and written to a
    /// draw list, and both lists are drawn.
    /// </summary>
    internal void RunTick()
    {
        // A pass fails on the thread glyphs are carried to the GPU on, where nothing above it would see the
        // failure: without this a scene whose glyphs stopped arriving would draw fewer and fewer of them and
        // still report a frame time inside its budget.
        if (_work.Failure is { } failure)
        {
            throw new InvalidOperationException(
                "The devtools-console scene could not carry its glyphs to the GPU.", failure);
        }

        _render = _host.NextFrame(default);
        _work.Wake();
        _frame++;
        _framesRun++;
    }

    /// <summary>
    /// One frame of the scene as a bench row times it (<see cref="FramePass"/>). A scene with no session of
    /// its own shows no publication tick; the renderer's report holds the rest.
    /// </summary>
    internal Action<long> FrameTick(TimeProvider time) =>
        new FramePass(
            RunTick,
            () => FrameEvidence.Of(_render!, shownTick: null),
            () => _render!.CompletedFrame,
            _host.CompletedFrameTime,
            _host.WaitForFrame,
            time).Tick;

    /// <summary>Stops the glyph thread, closes the host's window and shuts SDL down.</summary>
    public void Dispose() => Release();


    // What the host runs after its pump and before its bindings resolve, which is the one point of a frame on
    // the thread that draws where the tools' tree may be swapped (GameHost.InputStep). The console line is run
    // here, where a click of the pointer on the Run button would be answered: the tools have laid themselves
    // out by then, so the click is tested against the boxes this frame draws.
    private TakenInput TakeTheFramesInput(InputState input)
    {
        var took = _tools.WhatTheToolsTook(input);
        if (!_screen.IsOpen)
        {
            return took;
        }

        var refusal = _screen.ClickAndGiveWhatIsBound(ConsoleRunButton, _tools.AtMilliseconds);
        if (refusal == InputRefusal.None)
        {
            _linesRun++;
        }
        else
        {
            _linesRefused++;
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
        if (_drawsEveryCharacter)
        {
            _text!.Draw(RenderPass.Ui, _everyCharacter, Font, ToolsPixelSize, Vector2.Zero, SeenByNobody);
            _text.Draw(RenderPass.Ui, _everyCharacter, Font, TableLoad.PixelSize, Vector2.Zero, SeenByNobody);
        }
    }

    // The tools' own view, opened after the table's so that their widgets land over its rows. Nothing to do on
    // a frame with them shut, which is the closed row's whole frame.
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
        _toolsList.StartFrame(_screen.Tree.RectangleOf(WidgetTree.Root));
        _screen.Tree.WriteDrawList(_toolsList);
        drawer.Draw(_toolsList, UiScale.One, Font);
        _toolsQuads = _toolsList.Quads.Length;
        _toolsGlyphs = _toolsList.Glyphs.Length;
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
        _log.Dispose();
    }
}
