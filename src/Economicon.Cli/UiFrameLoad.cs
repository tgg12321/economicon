// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace Economicon.Cli;

/// <summary>
/// The <c>ui-frame-load</c> scene: the sample screen itself, drawn frame after frame while its own
/// simulation runs - ten thousand rows bound to a publication, the view scrolling a row every frame and
/// re-sorted once a second, a line chart taking a point per publication, tabs on screen and the chart's note
/// open under a rested pointer, with no developer tool anywhere near it
/// (work/m5-game-ui-tools/goal.md, <c>ui-frame-load</c>). What a frame costs here is what a game pays for
/// the screen it ships.
/// </summary>
/// <remarks>
/// The screen is the sample's own, laid out from the sample's own pack through the sample's own view
/// (<see cref="ScreenView"/>): the milestone is accepted on the screen it shipped, so this scene composes
/// that screen rather than rebuilding a table and a chart of its own (progress.md, T2). Only one GPU device
/// may exist in a process at a time, so a scene is released before another starts.
/// </remarks>
internal sealed partial class UiFrameLoad : IDisposable
{
    /// <summary>The width in pixels the epic measures the screen at (goal.md, <c>Performance</c>).</summary>
    internal const int SceneWidth = 2_560;

    /// <inheritdoc cref="SceneWidth"/>
    internal const int SceneHeight = 1_440;

    /// <summary>The simulation speed the scene runs at, the fastest a session has, as bind-load's does.</summary>
    internal const int SceneRate = 40;

    /// <summary>How often the table is sorted again: once a second at 144 frames a second.</summary>
    internal const int SortEveryFrames = 144;

    /// <summary>The rows beyond the ones its box shows whole that a table may lay out, one at each edge.</summary>
    internal const int RowsBeyondTheBox = 2;

    // One, because a frame here is run to its completion on the GPU before the next begins.
    private const int FramesInFlight = 1;

    // The sample's own simulation runs on one worker, which is what its program starts.
    private const int Workers = 1;
    private const int OrderCapacity = 16;
    private const int OrderPayloadBytes = 128;

    // Every quad, line and glyph the interface pass may put on the GPU in one frame, as the sample's own
    // program asks for: a pass that ran out of room would drop what it drew rather than report it.
    private const int SpritesAFrame = 4096;

    // The glyph atlas the screen's text is rasterized into, at the sample's own page size and budget.
    private const int AtlasPageSize = 512;
    private const int GlyphPixelsPerFrame = 4096;
    private const int LargestFontBytes = 1 << 20;

    // How long a pointer has rested on the chart by the time the scene's setup ends, past any delay a
    // tooltip's style can ask for, so the note is open on every frame the scene then draws.
    private const long RestedLongEnough = 10_000;

    // Setup frames: enough that every publication has arrived and every character the screen can show has
    // reached the atlas and the GPU. A ceiling and no budget: nothing here is measured.
    private const int MostSetupFrames = 512;
    private const int QuietFramesThatFillTheAtlas = 8;

    // What the picture is painted over where no widget stands, as the sample's own program paints it.
    private static readonly Rgba Background = new(12, 12, 12, 255);

    private readonly JsonLinesLog _log = new(Stream.Null, 0, LogLevel.Information);
    private readonly MetricSampler _metrics = new(8);
    private readonly PackSet _packs;
    private readonly DefDatabase _defs;
    private readonly FontLibrary _fonts;
    private readonly GlyphSupply _glyphs;
    private readonly ScreenView _view;
    private readonly UiDrawList _list;
    private readonly GameHost _host;
    private readonly int _font;
    private readonly int _width;
    private readonly int _height;
    private readonly int _rate;
    private readonly int _sortEveryFrames;

    // The table the scene scrolls and sorts, and the note it rests its pointer on, found by kind on the
    // screen the pack declared: nothing here names a widget of the sample's content.
    private readonly int _table;
    private readonly int _note;
    private readonly int _chart;

    private TextDrawer? _text;
    private UiDrawer? _drawer;
    private TextWorkThread? _work;

    private long _frame;
    private long _sortsRun;
    private long _framesWithNewRows;
    private long _changes;
    private long _compared;
    private long _rebuilt;
    private long _rowsLaidOut;
    private long _widgetsLaidOutAgain;
    private long _glyphRunsRebuilt;
    private long _changesOfAFrame;
    private long _framesThatScrolled;
    private int _scrollOffsetShown;
    // The frame the scene drew last, as the host reported it: a bench row's pass reads its evidence off this
    // straight after the frame, while the report still holds that frame (FrameEvidence).
    private FrameReport? _render;

    // The tick of the entries the last frame that took a publication of them showed, or -1 before the first.
    private long _shownEntryTick = -1;
    private long _publicationsShown;

    /// <summary>
    /// The scene drawn into a <paramref name="width"/> by <paramref name="height"/> picture, with its
    /// simulation running at <paramref name="rate"/> ticks a second and its table sorted again every
    /// <paramref name="sortEveryFrames"/> frames.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The sample's packs could not be loaded, read or drawn; the message names which.
    /// </exception>
    internal UiFrameLoad(int width, int height, int rate, int sortEveryFrames)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sortEveryFrames);

        _width = width;
        _height = height;
        _rate = rate;
        _sortEveryFrames = sortEveryFrames;
        _packs = OpenTheSamplesPacks();
        try
        {
            var (screens, themes, defs) = TheScreensOf(_packs);
            _defs = defs;
            (_fonts, _font, _glyphs) = TheTextOf(_packs, _log);
            _host = new GameHost(
                _log,
                new RendererSettings(FramesInFlight, SpritesAFrame, RendererSettings.DefaultUploadBytesPerFrame),
                width,
                height);
            var screen = new NamespacedId(SampleScreenPacks.MainScreenId);
            _view = new ScreenView(
                screens,
                screen,
                TheFaceOf(_fonts, _font),
                SampleScreenPacks.PixelSize,
                SampleScreenModule.DefaultLines,
                SampleScreenModule.DefaultEntries,
                PublicationHandover<PublishedLine>.MinimumBufferCount,
                themes.Resolve(SampleScreenPacks.Theme),

                // The screen's step button is never pressed here: this scene measures what a frame of it
                // costs, and a command would change what its own simulation publishes under the measurement.
                () => throw new InvalidOperationException(
                    "The ui-frame-load scene presses nothing on the screen it draws."));
            _list = _view.ADrawList(screens, screen, width, height);
            _table = TheOnlyWidgetOfKind(_view.Tree, WidgetTree.Table);
            _chart = TheOnlyWidgetOfKind(_view.Tree, WidgetTree.LineChart);
            _note = TheNoteAbout(_view.Tree, _chart);
        }
        catch
        {
            this.Dispose();
            throw;
        }
    }

    /// <summary>The scene at the size and speed the epic measures it at.</summary>
    internal static UiFrameLoad Full() =>
        new(SceneWidth, SceneHeight, SceneRate, SortEveryFrames);

    /// <summary>The rows the table's box shows whole, which is what a frame may lay out, give or take its edges.</summary>
    internal int VisibleRows =>
        Math.Max(0, _view.Tree.RectangleOf(_table).Height - TheTable().HeaderHeight) / TheTable().RowHeight;

    /// <summary>The frames of the pass that found entries the simulation had published since the last one.</summary>
    internal long FramesWithNewRows => _framesWithNewRows;

    /// <summary>The publications of the table's rows the pass's frames have shown.</summary>
    internal long PublicationsShown => _publicationsShown;

    /// <summary>The frames the pass has drawn.</summary>
    internal long Frames => _frame;

    /// <summary>
    /// The bytes the threads a frame hands work to have allocated: the renderer's upload thread and the
    /// thread the screen's glyphs are rasterized and carried to the GPU on. Reported beside the frame
    /// thread's own and judged by no rule, because rasterizing a glyph allocates by definition and a frame
    /// only wakes that thread (design section 4.2).
    /// </summary>
    internal long BytesTheLoadingThreadsAllocated =>
        _host.BytesTheLoadingThreadsAllocated + (_work?.BytesAllocated ?? 0);

    /// <summary>
    /// One frame: the wheel and, on a sorting frame, a header press are answered, the screen is laid out
    /// over whatever its simulation has published, and the picture is drawn and waited for.
    /// </summary>
    internal void Frame()
    {
        this.FrameOfTheEnginesOwn();
        _host.WaitForFrame();
    }

    /// <summary>
    /// The frame a bench row runs, timed by the pass that binds it: the intervals between the frames'
    /// completions on the GPU, or, under the nightly policy, the CPU frame with those intervals reported
    /// beside it (<see cref="FramePass"/>). Called once a pass, after <see cref="Start"/>.
    /// </summary>
    internal Action<long> FrameTick(TimeProvider time)
    {
        var pass = new FramePass(
            this.FrameOfTheEnginesOwn,
            () => FrameEvidence.Of(_render!, _host.Report.PublicationTick),
            () => _render!.CompletedFrame,
            _host.CompletedFrameTime,
            _host.WaitForFrame,
            time);

        // Every stage of the host's own frame is then recorded inside the pass's frame zone, so a captured
        // hitch says which part of the frame was slow (Economicon.Host.FrameZones).
        _host.Profiler = pass.Zones;
        return pass.Tick;
    }

    /// <summary>Releases the host, the packs and the threads the scene started.</summary>
    public void Dispose()
    {
        // The glyph thread writes into the atlas pages, which are the renderer's textures, so it stops
        // before the host whose renderer owns them.
        _work?.Dispose();
        _text?.Dispose();
        _host?.Dispose();
        _packs?.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }

    /// <summary>The table the scene scrolls and sorts, as the screen's own tree holds it.</summary>
    private TableWidget TheTable() => _view.Tree.StateOf<TableWidget>(_table);

    private void FrameOfTheEnginesOwn()
    {
        this.DriveTheTable();
        _render = _host.NextFrame(Background);
        _frame++;
        this.CountWhatTheFrameDid();

        // Asked for and never waited for: a frame costs what it draws, never what a glyph costs.
        _work!.Wake();
    }

    // What moves the table at the start of every frame: the view scrolls a row, wrapping at the last row its
    // box can show, and once a second the table is sorted again by one column after another in alternating
    // directions, so every column kind and both orders are sorted by over a pass.
    //
    // Straight on the table, which is how the drawn table scene drives it too, rather than through the wheel
    // and a header press: both of those move the one pointer onto the table, and the scene's shape asks for a
    // scrolling, re-sorting table and the note about the chart in the same frame (questions.md, A2).
    private void DriveTheTable()
    {
        var table = TheTable();
        var rows = table.Rows.RowCount - this.VisibleRows + 1;
        table.ScrollOffset = (int)(_frame % rows) * table.RowHeight;
        if (_frame % _sortEveryFrames != 0)
        {
            return;
        }

        var sort = _frame / _sortEveryFrames;
        table.SortBy(
            (int)(sort % table.Rows.ColumnCount),
            (sort % 2) == 0 ? SortDirection.Ascending : SortDirection.Descending);
        _sortsRun++;
    }

    private void CountWhatTheFrameDid()
    {
        var report = _host.Report;
        _changes += report.BindingChanges;
        _compared += report.RowsCompared;
        _rebuilt += report.RowsRebuilt;
        if (report.RowsCompared > 0)
        {
            _framesWithNewRows++;
        }

        if (_view.ShownEntryTick is { } tick && tick != _shownEntryTick)
        {
            _shownEntryTick = tick;
            _publicationsShown++;
        }

        var table = TheTable();

        // Whether the view moved, counted against where the frame before it left the table. A table that
        // stopped scrolling lays out the rows it laid out last frame and rebuilds no glyph run of them, so
        // its frame is lighter than the one the epic measures and every other count of the pass stays as it
        // was: nothing else here would notice (progress.md, adversary round 1). The first frame has nothing
        // to have moved from.
        if (_frame > 1 && table.ScrollOffset != _scrollOffsetShown)
        {
            _framesThatScrolled++;
        }

        _scrollOffsetShown = table.ScrollOffset;
        _rowsLaidOut = Math.Max(_rowsLaidOut, table.RowsLaidOut);
        _glyphRunsRebuilt = Math.Max(_glyphRunsRebuilt, table.CellTextsRebuilt);
        _changesOfAFrame = Math.Max(_changesOfAFrame, report.BindingChanges);

        // Past the first frame, which lays the screen out from nothing: what a frame of the load really
        // costs is what it has to lay out again, and a cache that worked leaves only what moved.
        if (_frame > 1)
        {
            _widgetsLaidOutAgain = Math.Max(_widgetsLaidOutAgain, _view.Tree.WidgetsLaidOutAgain);
        }
    }

    // One frame of the screen, on the thread that draws: the drawer is built on the first of them, because
    // only a frame carries the renderer it needs.
    private void Draw(ViewFrame frame, ViewLease<PublishedLine> lease)
    {
        var text = _text;
        if (text is null)
        {
            text = new TextDrawer(frame.Renderer, _glyphs);
            _drawer = new UiDrawer(frame.Renderer, text);
            Volatile.Write(ref _text, text);
        }

        var (width, height) = frame.SizeInPixels;
        frame.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(width, height));
        text.StartFrame();
        _view.Frame(lease, width, height, UiScale.One, _list);
        _drawer!.Draw(_list, UiScale.One, _font);

        // What this frame's take of the table's publication came to, through the host's own frame report,
        // which is the path a game and an agent read it by (goal.md, *Visibility*).
        frame.ReportBinding(_view.EntryChangesApplied, _view.EntryRowsCompared, TheTable().RowsRebuilt);
    }

}
