// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The <c>table-load</c> scene drawn: the same table, rows changing, scrolling and re-sorting as the CPU-only
/// load, laid out into a draw list and then drawn with real glyphs through the interface pass of a GPU device
/// (goal.md, <c>Performance</c>). What a frame costs here is the table's own work plus the draw the engine
/// does for it, which is what a game pays.
/// </summary>
public sealed class DrawnTableLoad : IDisposable
{
    /// <summary>A row's height in logical units, which with the area's height is what fits on a screen.</summary>
    public const int RowHeight = TableLoad.RowHeight;

    // A table lays out the rows its area shows and up to two beyond it; the scene's sprite capacity is sized
    // for the most such a frame can draw, one background and one box a row's cells plus every cell's glyphs.
    private const int RowsBeyondTheArea = 2;

    // Filling the atlas: the characters a cell can show only appear as rows change and the view scrolls, so
    // the atlas is filled over real frames and is judged full once that many in a row rasterized nothing new.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the atlas may take to fill before the scene gives up, well above what it has ever
    // needed: a scene whose glyphs never settle would otherwise warm up for ever.
    private const int MostFramesFillingTheAtlas = 256;

    private readonly UiScene _scene;
    private readonly TableLoad _load;

    private long _frame;

    private DrawnTableLoad(
        string name,
        TableLoadSize size,
        int warmUpFrames,
        int measuredFrames,
        int sortEveryFrames)
    {
        _scene = UiScene.Of(name, size.AreaWidth, size.AreaHeight, SpritesFor(size), UiScene.NoLines);
        try
        {
            // The scene is built first because a table lays its cells out in the scene's face as it is built.
            _load = new TableLoad(
                TimeProvider.System, size, _scene.Face, warmUpFrames, measuredFrames, sortEveryFrames);

            FillTheAtlas();
        }
        catch
        {
            _scene.Dispose();
            throw;
        }
    }

    /// <summary>The scene at the shape goal.md's budget names (goal.md, <c>Performance</c>).</summary>
    public static DrawnTableLoad Full(int warmUpFrames, int measuredFrames, int sortEveryFrames) =>
        new("table-load", TableLoadSize.Full, warmUpFrames, measuredFrames, sortEveryFrames);

    /// <summary>
    /// The same scene at a smaller size, which is how the test suite runs the load: the same rows changing,
    /// scrolling and re-sorting, through the same code, in an area a fast test can draw.
    /// </summary>
    public static DrawnTableLoad AtSize(
        int rows,
        int areaWidth,
        int areaHeight,
        int warmUpFrames,
        int measuredFrames,
        int sortEveryFrames) =>
        new(
            "table-load-small",
            new TableLoadSize(rows, areaWidth, areaHeight),
            warmUpFrames,
            measuredFrames,
            sortEveryFrames);

    /// <summary>The GPU the scene drew on, as SDL names it.</summary>
    public string? GpuBackend => _scene.GpuBackend;

    /// <summary>The GPU device the scene drew on, as SDL names it.</summary>
    public string? GpuDevice => _scene.GpuDevice;

    /// <summary>The sorts the frames so far ran.</summary>
    public long SortsRun => _load.SortsRun;

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    public int UiDrawCalls => _scene.UiDrawCalls;

    /// <summary>The bytes the upload and glyph threads have allocated since the scene started.</summary>
    public long BytesTheOtherThreadsAllocated => _scene.BytesTheOtherThreadsAllocated;

    /// <inheritdoc cref="TableLoad.Counts"/>
    internal IReadOnlyDictionary<string, long> Counts() => _load.Counts();

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    public string Produced => FormattableString.Invariant(
        $"{_load.Produced}, {_scene.LastText.GlyphsDrawn} glyphs drawn in {UiDrawCalls} interface draw calls");

    /// <summary>
    /// What the last frame laid out and drew, as one JSON object, or the JSON <c>null</c> before the first
    /// frame: the widgets and rows it laid out, the glyph runs it rebuilt and the draw calls its interface
    /// pass issued, with where the view was and what it wrote (goal.md, <c>Visibility</c>). Built here and
    /// nowhere else, so a measured frame never pays for it.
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
                writer.WriteNumber("frame", _load.LastFrame);
                writer.WriteNumber("widgetsLaidOut", _load.WidgetsLaidOutAgain);
                writer.WriteNumber("rowsLaidOut", _load.RowsLaidOut);
                writer.WriteNumber("glyphRunsRebuilt", _load.CellTextsRebuilt);
                writer.WriteNumber("uiDrawCalls", UiDrawCalls);
                writer.WriteNumber("sortsRun", _load.SortsRun);
                writer.WriteNumber("scrollOffset", _load.ScrollOffset);
                writer.WriteNumber("glyphsDrawn", _scene.LastText.GlyphsDrawn);
                writer.WriteNumber("quads", _load.DrawList.Quads.Length);
                writer.WriteNumber("glyphRuns", _load.DrawList.GlyphRuns.Length);
                writer.WriteNumber("glyphs", _load.DrawList.Glyphs.Length);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>What happens to the table between frames: rows change and the view scrolls a row.</summary>
    public void BeforeTick() => _load.BeforeFrame(_frame);

    /// <summary>One frame: the table is sorted where the frame falls on a sort, laid out, and drawn.</summary>
    public void RunTick()
    {
        _load.RunFrame(_frame);
        _scene.DrawOneFrame(_load.DrawList, UiScale.One);
        _frame++;
    }

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder => _scene.MeasuredUnder;

    /// <summary>One frame of the scene as a bench row times it (<see cref="UiScene.FrameTick"/>).</summary>
    internal Action<long> FrameTick(TimeProvider time) => _scene.FrameTick(RunTick, time);

    /// <summary>Releases the scene's GPU objects and shuts SDL down.</summary>
    public void Dispose() => _scene.Dispose();

    /// <summary>The most quads and glyphs a frame of a table of that size draws.</summary>
    internal static int SpritesFor(TableLoadSize size)
    {
        var rowSlots = size.VisibleRows + RowsBeyondTheArea;
        return (rowSlots * (1 + TableLoad.Columns))
            + (rowSlots * TableLoad.Columns * TableWidget.CharactersPerCell);
    }

    // Every character the table can show reaches the atlas and the GPU before the first frame a caller runs,
    // so no frame of the pass rasterizes, uploads or allocates for a character it has not seen. The frames
    // this takes are the scene's own and are forgotten afterwards, so the pass's counts are only the pass's.
    private void FillTheAtlas()
    {
        var quiet = 0;
        while (quiet < QuietFramesThatFillTheAtlas)
        {
            if (_frame >= MostFramesFillingTheAtlas)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"The drawn table's glyphs were still arriving after {_frame} frames of warm-up."));
            }

            var cached = _scene.LastText.Atlas.GlyphsCached;
            BeforeTick();
            RunTick();
            _scene.FillTheAtlas(_load.DrawList, UiScale.One);
            quiet = _scene.LastText.Atlas.GlyphsCached == cached ? quiet + 1 : 0;
        }

        _load.Restart();
        _frame = 0;
    }
}
