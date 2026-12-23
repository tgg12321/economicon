// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The <c>widgets-load</c> scene: two thousand widgets of every kind the engine has, as a grid of panels each
/// holding a label, a button, a checkbox, a list, tabs over a table and a tooltip of its own, with the pointer
/// hovering a different widget every frame and a tooltip opening every so many frames (goal.md,
/// <c>Performance</c>). What a frame costs here is answering the pointer and drawing a screen whose widgets
/// keep the boxes they were given, which is what a game's interface does between one change and the next.
/// </summary>
public sealed partial class WidgetsLoad : IDisposable
{
    /// <summary>The widgets the screen holds at the shape the budget was measured on, the root among them.</summary>
    public const int Widgets = 2_000;

    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    public const int SceneHeight = 1_440;

    /// <summary>How often a tooltip opens at the shape the budget was measured on.</summary>
    public const int TooltipEveryFrames = 30;

    /// <summary>The rows a panel's list and a panel's table each show.</summary>
    public const int RowsShown = 3;

    /// <summary>The tabs a panel's tabs widget holds, which is what its header strip lays out.</summary>
    public const int TabsPerPanel = 2;

    // The widgets one panel is: its own column, a label, a button, a checkbox, a list, the tabs, the two
    // areas the tabs hold (a scroll container of the table, and the other tab), the table, and the tooltip
    // the button owns.
    private const int WidgetsPerPanel = 10;

    // The panels a grid row holds, which with the rows is what fixes a panel's share of the screen: twenty
    // across 2,560 pixels leaves a panel wide enough for two columns of a table.
    private const int PanelsPerRow = 20;

    // The smallest screen the scene can be: the root, one grid row and one whole panel.
    private const int SmallestScene = 2 + WidgetsPerPanel;

    // The shortest cycle a tooltip can open in: one frame of the pointer moving, one that puts it on the
    // button and one that rests it there.
    private const int ShortestTooltipCycle = 3;

    // A table and a list lay out the rows their box shows and up to two beyond it, so a panel's buffers hold
    // that many slots of quads, runs and glyphs and are never grown again.
    private const int RowsBeyondTheBox = 2;

    // The rows the sources hold, which is more than a panel shows, so every list and table has rows it keeps
    // out of sight as a real screen does.
    private const int SourceRows = 16;

    // The text's size in pixels, as the other interface scenes use, and the heights the parts of a panel are
    // given in logical units at that size.
    private const int PixelSize = 8;
    private const int LabelHeight = 14;
    private const int RowHeight = 12;
    private const int TabHeaderHeight = 14;
    private const int TabHeaderPadding = 4;

    // The longest string the scene lays out ("checkbox 1999" and the like), which is what a label's, a
    // header's and a note's glyphs are counted by.
    private const int LongestLabel = 16;

    // The columns a panel's table shows: a name and a whole number, two of the three kinds a table formats.
    private const int TableColumns = 2;

    // Filling the atlas: a frame draws every panel, so the characters arrive in the first frames, and the
    // fill is judged done once that many frames in a row rasterized nothing new.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the fill may take before the scene gives up, well above what it has needed.
    private const int MostFramesFillingTheAtlas = 256;

    // What the clock moves on by between frames the pointer moves in: one frame at 144 a second, so a hover
    // is timed as a game would time it.
    private const int MillisecondsAFrame = 7;

    private static readonly string[] TableHeaders = ["good", "stock"];
    private static readonly string[] TabHeaders = ["rows", "other"];

    private readonly UiScene _scene;
    private readonly WidgetTree _tree;
    private readonly UiDrawList _list;

    /// <summary>The button of each panel, which is what the pointer rests on to open that panel's note.</summary>
    private readonly int[] _buttons;

    /// <summary>The note each panel's button owns, which the report asks whether a frame left open.</summary>
    private readonly TooltipWidget[] _tooltips;

    /// <summary>The list and the table of each panel, whose rows a layout lays out and the report counts.</summary>
    private readonly ListWidget[] _lists;
    private readonly TableWidget[] _tables;
    private readonly int _widthInPixels;
    private readonly int _heightInPixels;
    private readonly int _tooltipEveryFrames;
    private readonly int _widgetsLaidOutOnTheFirstLayout;

    private int _pointerX;
    private int _pointerY;
    private int _hovered = 1;
    private int _restingPanel;
    private long _atMilliseconds;
    private long _frame;
    private long _framesRun;
    private long _tooltipsOpened;
    private bool _tooltipIsOpen;

    private WidgetsLoad(
        string name, int widgets, int widthInPixels, int heightInPixels, int tooltipEveryFrames)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(widgets, SmallestScene, nameof(widgets));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightInPixels);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            tooltipEveryFrames, ShortestTooltipCycle, nameof(tooltipEveryFrames));

        _widthInPixels = widthInPixels;
        _heightInPixels = heightInPixels;
        _tooltipEveryFrames = tooltipEveryFrames;

        var panels = PanelsThatFit(widgets);
        var extraLabels = widgets - WidgetsOf(panels);
        _scene = UiScene.Of(
            name, widthInPixels, heightInPixels, SpritesOf(panels, extraLabels), UiScene.NoLines);
        try
        {
            _tree = new WidgetTree();
            _buttons = new int[panels];
            _tooltips = new TooltipWidget[panels];
            _lists = new ListWidget[panels];
            _tables = new TableWidget[panels];
            BuildTheScreen(extraLabels, widthInPixels);
            _list = new UiDrawList(
                new DrawQuad[QuadsPerPanel * panels],
                new DrawGlyphRun[(GlyphRunsPerPanel * panels) + extraLabels],
                new LaidOutGlyph[(GlyphsPerPanel * panels) + (LongestLabel * extraLabels)]);

            _tree.LayOut(widthInPixels, heightInPixels);
            _widgetsLaidOutOnTheFirstLayout = _tree.WidgetsLaidOutAgain;
            FillTheAtlas();
        }
        catch
        {
            _scene.Dispose();
            throw;
        }
    }

    /// <summary>The scene at the shape goal.md's budget names (goal.md, <c>Performance</c>).</summary>
    public static WidgetsLoad Full() =>
        new("widgets-load", Widgets, SceneWidth, SceneHeight, TooltipEveryFrames);

    /// <summary>
    /// The same scene with fewer widgets in a smaller target, which is how the test suite runs it: the same
    /// panels, the same pointer walk and the same tooltip openings, through the same code.
    /// </summary>
    public static WidgetsLoad AtSize(int widgets, int areaWidth, int areaHeight, int tooltipEveryFrames) =>
        new("widgets-load-small", widgets, areaWidth, areaHeight, tooltipEveryFrames);

    /// <summary>The GPU the scene drew on, as SDL names it.</summary>
    public string? GpuBackend => _scene.GpuBackend;

    /// <summary>The GPU device the scene drew on, as SDL names it.</summary>
    public string? GpuDevice => _scene.GpuDevice;

    /// <summary>The widgets the screen holds, the root among them.</summary>
    public int WidgetCount => _tree.Count;

    /// <summary>The panels of every widget kind the screen holds.</summary>
    public int Panels => _buttons.Length;

    /// <summary>The frames so far that left a tooltip open.</summary>
    public long TooltipsOpened => _tooltipsOpened;

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    public int UiDrawCalls => _scene.UiDrawCalls;

    /// <summary>The bytes the upload and glyph threads have allocated since the scene started.</summary>
    public long BytesTheOtherThreadsAllocated => _scene.BytesTheOtherThreadsAllocated;

    private static WidgetLooks Looks => WidgetLooks.Neutral;

    // The row slots a list or a table holds: the rows its box shows and the two a realization keeps beyond it.
    private static int RowSlots => RowsShown + RowsBeyondTheBox;

    // What one panel can put in a frame's draw list, counted from what each kind writes: the button's face,
    // the checkbox's box and its tick, the list's background and a quad a row slot, the table's column
    // headers and a background and a cell box a row slot, the tabs' strip and a header a tab, and the
    // tooltip's note.
    private static int QuadsPerPanel =>
        1 + 2 + (1 + RowSlots) + (TableColumns + (RowSlots * (1 + TableColumns))) + (1 + TabsPerPanel) + 1;

    // A glyph run a text: the three labels, a row slot of the list, every cell of the table, a column header,
    // a tab header and the tooltip's note.
    private static int GlyphRunsPerPanel =>
        3 + RowSlots + (RowSlots * TableColumns) + TableColumns + TabsPerPanel + 1;

    // The characters those runs can hold: a row's and a cell's text is as long as a table cell may be, and
    // the labels, the headers and the note are the strings the scene itself writes.
    private static int GlyphsPerPanel =>
        ((RowSlots + (RowSlots * TableColumns)) * TableWidget.CharactersPerCell)
        + ((3 + TableColumns + TabsPerPanel + 1) * LongestLabel);

    /// <summary>
    /// What happens to the screen between frames and is not measured as part of one: where the pointer is
    /// about to be and what the clock will say. The cycle's last frame rests the pointer where the frame
    /// before it put it, on a button a tooltip belongs to, with the clock moved past the tooltip's delay.
    /// </summary>
    public void BeforeTick()
    {
        var inCycle = _frame % _tooltipEveryFrames;
        if (inCycle == _tooltipEveryFrames - 2)
        {
            // A panel of its own each cycle, so the tooltips of the whole screen take their turn.
            _restingPanel = (int)((_frame / _tooltipEveryFrames) % _buttons.Length);
            _atMilliseconds += MillisecondsAFrame;
            PointAt(_buttons[_restingPanel]);
        }
        else if (inCycle == _tooltipEveryFrames - 1)
        {
            // The same point at a later time: the pointer has rested on the button for the whole delay, which
            // is what opens the tooltip. The point is left where the frame before put it.
            _atMilliseconds += Looks.Tooltip.DelayInMilliseconds;
        }
        else
        {
            // The next widget of the tree, so a frame's hit test lands on another kind than the frame before.
            _hovered = _hovered + 1 < _tree.Count ? _hovered + 1 : 1;
            _atMilliseconds += MillisecondsAFrame;
            PointAt(_hovered);
        }
    }

    /// <summary>
    /// One frame: the pointer is reported to the screen, which is laid out, written to a draw list and drawn.
    /// The pointer comes first because a response belongs in the first frame begun after the event (goal.md,
    /// <c>Decisions already made</c>).
    /// </summary>
    public void RunTick()
    {
        _tree.ReportPointer(
            new PointerFrame(_pointerX, _pointerY) { AtMilliseconds = _atMilliseconds }, Looks);
        _tree.LayOut(_widthInPixels, _heightInPixels);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, Looks);
        _scene.DrawOneFrame(_list, UiScale.One);

        _tooltipIsOpen = _tooltips[_restingPanel].IsOpen(_tree, Looks);
        if (_tooltipIsOpen)
        {
            _tooltipsOpened++;
        }

        _frame++;
        _framesRun++;
    }

    /// <summary>Releases the scene's GPU objects and shuts SDL down.</summary>
    public void Dispose() => _scene.Dispose();


    // Where the pointer is about to be: the middle of a widget's own box, so the frame's hit test really
    // lands on it.
    private void PointAt(int widget)
    {
        var box = _tree.PixelRectangleOf(widget);
        _pointerX = Math.Clamp(box.X + (box.Width / 2), 0, _widthInPixels - 1);
        _pointerY = Math.Clamp(box.Y + (box.Height / 2), 0, _heightInPixels - 1);
    }

    // Every character the screen draws reaches the atlas and the GPU before the first frame a caller runs, so
    // no frame of the pass rasterizes, uploads or allocates for a character it has not seen. A note is drawn
    // only while it is open, so the pointer rests on one button for the whole fill: from its second frame a
    // note is open, and every note is the same word and digits as the labels around it.
    private void FillTheAtlas()
    {
        _restingPanel = 0;
        PointAt(_buttons[_restingPanel]);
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
            _atMilliseconds += Looks.Tooltip.DelayInMilliseconds;
            RunTick();
            _scene.FillTheAtlas(_list, UiScale.One);
            quiet = _scene.LastText.Atlas.GlyphsCached == cached ? quiet + 1 : 0;
        }

        _frame = 0;
        _framesRun = 0;
        _tooltipsOpened = 0;
    }
}
