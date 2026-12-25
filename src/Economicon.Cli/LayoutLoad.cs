// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The <c>layout-load</c> scene: five thousand widgets nested as rows inside columns inside rows, laid out
/// and drawn every frame while one widget's text changes, and the whole screen laid out again whenever the
/// scale changes under it (goal.md, <c>Performance</c>). What a frame costs here is the tree's own work: the
/// cache answering a screen nothing moved in, and the sweep a scale change forces.
/// </summary>
public sealed class LayoutLoad : IDisposable
{
    /// <summary>The widgets the screen holds at the shape the budget was measured on, the root among them.</summary>
    public const int Widgets = 5_000;

    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    public const int SceneHeight = 1_440;

    /// <summary>A row's height in logical units, the same as the table load's.</summary>
    public const int RowHeight = TableLoad.RowHeight;

    /// <summary>The columns of the one table on the screen, which is the text that changes every frame.</summary>
    public const int TableColumns = 4;

    /// <summary>The rows of that table the screen shows.</summary>
    public const int TableVisibleRows = 4;

    // The smallest screen the scene can be: the root, the table whose text changes, and the container the
    // nested rows and columns hang under.
    private const int SmallestScene = 3;

    // The table's own height in logical units, which is what fixes the rows it shows whatever the scale.
    private const int TableHeight = TableVisibleRows * RowHeight;

    // Rows enough that the table is a real one and the changing row is never its only row.
    private const int TableRows = 64;

    // The children a container holds, so that five thousand widgets nest six deep rather than lying flat:
    // what the cache has to answer is a deep screen, not a wide one.
    private const int FanOut = 4;

    // The text's size in pixels, as the table load's, so the glyphs a cell shows are the same ones.
    private const int PixelSize = 8;

    // A table lays out the rows its area shows and up to two beyond it.
    private const int RowsBeyondTheArea = 2;

    // Filling the atlas: a cell's characters only appear as its numbers move, so the atlas is filled over
    // real frames and is judged full once that many in a row rasterized nothing new.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the atlas may take to fill before the scene gives up, well above what it has needed.
    private const int MostFramesFillingTheAtlas = 256;

    private readonly UiScene _scene;
    private readonly TableLoadRows _rows;
    private readonly TableWidget _table;
    private readonly WidgetTree _tree;
    private readonly UiDrawList _list;
    private readonly int _widthInPixels;
    private readonly int _heightInPixels;
    private readonly int _scaleEveryFrames;

    private UiScale _scale = UiScale.One;
    private long _frame;
    private long _framesRun;
    private long _scaleChangesRun;

    private LayoutLoad(string name, int widgets, int widthInPixels, int heightInPixels, int scaleEveryFrames)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(widgets, SmallestScene, nameof(widgets));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scaleEveryFrames);

        // The screen is laid out in as many logical units as fit the target, so the coarser of the two scales
        // is the smaller screen: a target that cannot hold the table there would show fewer rows at one scale
        // than at the other and measure two different screens.
        ArgumentOutOfRangeException.ThrowIfLessThan(
            ScaleWhenChanged.LogicalOf(heightInPixels), TableHeight, nameof(heightInPixels));

        _widthInPixels = widthInPixels;
        _heightInPixels = heightInPixels;
        _scaleEveryFrames = scaleEveryFrames;

        var rowSlots = TableVisibleRows + RowsBeyondTheArea;
        var sprites = (rowSlots * (1 + TableColumns))
            + (rowSlots * TableColumns * TableWidget.CharactersPerCell);

        _scene = UiScene.Of(name, widthInPixels, heightInPixels, sprites, UiScene.NoLines);
        try
        {
            _rows = new TableLoadRows(TableRows, TableColumns);

            // The columns are sized for the narrower of the two screens, so a scale change moves the cells
            // without taking a column off the edge and leaving its text unlaid.
            Span<int> columnWidths = stackalloc int[TableColumns];
            columnWidths.Fill(ScaleWhenChanged.LogicalOf(widthInPixels) / TableColumns);

            // The scene is built before the table because a table lays its cells out in the scene's face.
            _table = new TableWidget(_rows, columnWidths, RowHeight, _scene.Face, PixelSize);
            _tree = TreeOf(widgets, _table);
            _list = new UiDrawList(
                new DrawQuad[rowSlots * (1 + TableColumns)],
                new DrawGlyphRun[rowSlots * TableColumns],
                new LaidOutGlyph[rowSlots * TableColumns * TableWidget.CharactersPerCell]);

            FillTheAtlas();
        }
        catch
        {
            _scene.Dispose();
            throw;
        }
    }

    /// <summary>The scene at the shape goal.md's budget names (goal.md, <c>Performance</c>).</summary>
    public static LayoutLoad Full(int scaleEveryFrames) =>
        new("layout-load", Widgets, SceneWidth, SceneHeight, scaleEveryFrames);

    /// <summary>
    /// The same scene with fewer widgets in a smaller target, which is how the test suite runs it: the same
    /// nesting, the same changing text and the same scale changes, through the same code.
    /// </summary>
    public static LayoutLoad AtSize(int widgets, int areaWidth, int areaHeight, int scaleEveryFrames) =>
        new("layout-load-small", widgets, areaWidth, areaHeight, scaleEveryFrames);

    /// <summary>The GPU the scene drew on, as SDL names it.</summary>
    public string? GpuBackend => _scene.GpuBackend;

    /// <summary>The GPU device the scene drew on, as SDL names it.</summary>
    public string? GpuDevice => _scene.GpuDevice;

    /// <summary>The widgets the screen holds, the root among them.</summary>
    public int WidgetCount => _tree.Count;

    /// <summary>The scale changes the frames so far ran.</summary>
    public long ScaleChangesRun => _scaleChangesRun;

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    public int UiDrawCalls => _scene.UiDrawCalls;

    /// <summary>The bytes the upload and glyph threads have allocated since the scene started.</summary>
    public long BytesTheOtherThreadsAllocated => _scene.BytesTheOtherThreadsAllocated;

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    public string Produced => FormattableString.Invariant(
        $"{_framesRun} frames of {_tree.Count} widgets nested in rows and columns, {_scaleChangesRun} scale changes, {_tree.StaleSweeps} sweeps of the whole screen, {_scene.LastText.GlyphsDrawn} glyphs drawn in {UiDrawCalls} interface draw calls");

    // The coarser of the two scales the scene moves between: three pixels to two logical units, which is a
    // ratio a display really reports and leaves the screen whole logical units at both scales.
    private static UiScale ScaleWhenChanged => UiScale.OfRatio(3, 2);

    /// <summary>
    /// What the last frame laid out and drew, as one JSON object, or the JSON <c>null</c> before the first
    /// frame: the widgets and rows it laid out, the glyph runs it rebuilt and the draw calls its interface
    /// pass issued, with the scale it was laid out at (goal.md, <c>Visibility</c>). Built here and nowhere
    /// else, so a measured frame never pays for it.
    /// </summary>
    public string LastFrameJson
    {
        get
        {
            if (_frame == 0)
            {
                return "null";
            }

            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("frame", _frame - 1);
                writer.WriteNumber("widgets", _tree.Count);
                writer.WriteNumber("widgetsLaidOut", _tree.WidgetsLaidOutAgain);
                writer.WriteNumber("rowsLaidOut", _table.RowsLaidOut);
                writer.WriteNumber("glyphRunsRebuilt", _table.CellTextsRebuilt);
                writer.WriteNumber("uiDrawCalls", UiDrawCalls);
                writer.WriteNumber("scaleNumerator", _scale.Numerator);
                writer.WriteNumber("scaleDenominator", _scale.Denominator);
                writer.WriteNumber("scaleChangesRun", _scaleChangesRun);
                writer.WriteNumber("staleSweeps", _tree.StaleSweeps);
                writer.WriteNumber("glyphsDrawn", _scene.LastText.GlyphsDrawn);
                writer.WriteNumber("quads", _list.Quads.Length);
                writer.WriteNumber("glyphRuns", _list.GlyphRuns.Length);
                writer.WriteNumber("glyphs", _list.Glyphs.Length);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// What happens to the screen between frames and is not measured as part of one: one widget's text
    /// changes, and every so many frames the display's scale changes under the whole screen.
    /// </summary>
    public void BeforeTick()
    {
        // A row the area shows, so the change really reaches a cell's text and the glyphs drawn for it.
        _rows.Change((int)(_frame % TableVisibleRows), 1);

        if (_frame > 0 && (_frame % _scaleEveryFrames) == 0)
        {
            _scale = _scale == UiScale.One ? ScaleWhenChanged : UiScale.One;
            _scaleChangesRun++;
        }
    }

    /// <summary>One frame: the screen is laid out at the frame's scale, written to a draw list and drawn.</summary>
    public void RunTick()
    {
        LayOutTheFrame();
        DrawTheFrame();
    }

    /// <summary>
    /// The frame's layout and draw list alone, which is the part of it the goal states a budget of its own
    /// for (goal.md, <c>Performance</c>). <see cref="DrawTheFrame"/> draws what it wrote.
    /// </summary>
    internal void LayOutTheFrame()
    {
        _tree.LayOut(_widthInPixels, _heightInPixels, _scale);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        _frame++;
        _framesRun++;
    }

    /// <summary>Draws the list the last <see cref="LayOutTheFrame"/> wrote, at the scale it was laid out at.</summary>
    internal void DrawTheFrame() => _scene.DrawOneFrame(_list, _scale);

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder => _scene.MeasuredUnder;

    /// <summary>One frame of the scene as a bench row times it (<see cref="UiScene.FrameTick"/>).</summary>
    internal Action<long> FrameTick(TimeProvider time) => _scene.FrameTick(RunTick, time);

    /// <summary>Releases the scene's GPU objects and shuts SDL down.</summary>
    public void Dispose() => _scene.Dispose();

    // Five thousand widgets as rows inside columns inside rows: the table whose text changes hangs at the top
    // of the screen, and everything below it is containers filled breadth first. Breadth first is the order
    // the flat tree keeps children in, so filling container after container in index order fills it level by
    // level and every container's children land in one span.
    private static WidgetTree TreeOf(int widgets, TableWidget table)
    {
        var tree = new WidgetTree();
        var rowKind = tree.KindFor(WidgetTree.Row);
        var columnKind = tree.KindFor(WidgetTree.Column);

        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Height = TableHeight },
            table,
            id: "table");
        var nested = tree.Add(WidgetTree.Root, columnKind, new WidgetLayout { Grow = 1 }, id: "nested");

        var remaining = widgets - tree.Count;
        for (var parent = nested; remaining > 0; parent++)
        {
            var children = Math.Min(FanOut, remaining);
            var kind = tree.KindOf(parent) == columnKind ? rowKind : columnKind;
            for (var child = 0; child < children; child++)
            {
                tree.Add(
                    parent,
                    kind,
                    new WidgetLayout { Grow = 1 },
                    id: string.Create(CultureInfo.InvariantCulture, $"nested-{tree.Count}"));
            }

            remaining -= children;
        }

        return tree;
    }

    // Every character a cell can show reaches the atlas and the GPU before the first frame a caller runs, so
    // no frame of the pass rasterizes, uploads or allocates for a character it has not seen. The frames this
    // takes are the scene's own and are forgotten afterwards, so the pass's counts are only the pass's.
    private void FillTheAtlas()
    {
        var quiet = 0;
        while (quiet < QuietFramesThatFillTheAtlas)
        {
            if (_frame >= MostFramesFillingTheAtlas)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"The screen's glyphs were still arriving after {_frame} frames of warm-up."));
            }

            var cached = _scene.LastText.Atlas.GlyphsCached;

            // Every cell, not the one row a frame of the pass changes: the characters a cell can show are
            // found by formatting its values, so a warm-up that rebuilt one row's text a frame would still be
            // meeting new characters frames into the pass. The scale changes with every frame for the same
            // reason, so both of the pass's layouts lay their glyphs out here.
            _rows.Change(0, TableVisibleRows);
            _scale = _scale == UiScale.One ? ScaleWhenChanged : UiScale.One;
            RunTick();
            _scene.FillTheAtlas(_list, _scale);
            quiet = _scene.LastText.Atlas.GlyphsCached == cached ? quiet + 1 : 0;
        }

        _frame = 0;
        _framesRun = 0;
        _scaleChangesRun = 0;
    }
}
