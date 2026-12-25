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

    // The shortest cycle a tooltip can open in: one frame of the pointer moving, one that puts it on the
    // button and one that rests it there.
    private const int ShortestTooltipCycle = 3;

    // Filling the atlas: a frame draws every panel, so the characters arrive in the first frames, and the
    // fill is judged done once that many frames in a row rasterized nothing new.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the fill may take before the scene gives up, well above what it has needed.
    private const int MostFramesFillingTheAtlas = 256;

    // What the clock moves on by between frames the pointer moves in: one frame at 144 a second, so a hover
    // is timed as a game would time it.
    private const int MillisecondsAFrame = 7;

    private readonly UiScene _scene;
    private readonly WidgetTree _tree;
    private readonly WidgetPanels _panels;
    private readonly UiDrawList _list;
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
        ArgumentOutOfRangeException.ThrowIfLessThan(widgets, WidgetPanels.SmallestScene, nameof(widgets));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightInPixels);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            tooltipEveryFrames, ShortestTooltipCycle, nameof(tooltipEveryFrames));

        _widthInPixels = widthInPixels;
        _heightInPixels = heightInPixels;
        _tooltipEveryFrames = tooltipEveryFrames;

        var panels = WidgetPanels.PanelsThatFit(widgets);
        var extraLabels = widgets - WidgetPanels.WidgetsOf(panels);
        _scene = UiScene.Of(
            name, widthInPixels, heightInPixels, WidgetPanels.SpritesOf(panels, extraLabels), UiScene.NoLines);
        try
        {
            _tree = new WidgetTree();
            _panels = new WidgetPanels(_tree, _scene.Face, widgets, widthInPixels);
            _list = new UiDrawList(
                new DrawQuad[WidgetPanels.QuadsOf(panels)],
                new DrawGlyphRun[WidgetPanels.GlyphRunsOf(panels, extraLabels)],
                new LaidOutGlyph[WidgetPanels.GlyphsOf(panels, extraLabels)]);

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
    public int Panels => _panels.Panels;

    /// <summary>The frames so far that left a tooltip open.</summary>
    public long TooltipsOpened => _tooltipsOpened;

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    public int UiDrawCalls => _scene.UiDrawCalls;

    /// <summary>The bytes the upload and glyph threads have allocated since the scene started.</summary>
    public long BytesTheOtherThreadsAllocated => _scene.BytesTheOtherThreadsAllocated;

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
            _restingPanel = (int)((_frame / _tooltipEveryFrames) % _panels.Panels);
            _atMilliseconds += MillisecondsAFrame;
            PointAt(_panels.ButtonOf(_restingPanel));
        }
        else if (inCycle == _tooltipEveryFrames - 1)
        {
            // The same point at a later time: the pointer has rested on the button for the whole delay, which
            // is what opens the tooltip. The point is left where the frame before put it.
            _atMilliseconds += NeutralLook.TooltipDelay;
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
            new PointerFrame(_pointerX, _pointerY) { AtMilliseconds = _atMilliseconds });
        _tree.LayOut(_widthInPixels, _heightInPixels);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        _scene.DrawOneFrame(_list, UiScale.One);

        _tooltipIsOpen = _panels.TooltipOf(_restingPanel).IsOpen(_tree, NeutralLook.TooltipDelay);
        if (_tooltipIsOpen)
        {
            _tooltipsOpened++;
        }

        _frame++;
        _framesRun++;
    }

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder => _scene.MeasuredUnder;

    /// <summary>One frame of the scene as a bench row times it (<see cref="UiScene.FrameTick"/>).</summary>
    internal Action<long> FrameTick(TimeProvider time) => _scene.FrameTick(RunTick, time);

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
        PointAt(_panels.ButtonOf(_restingPanel));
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
            _atMilliseconds += NeutralLook.TooltipDelay;
            RunTick();
            _scene.FillTheAtlas(_list, UiScale.One);
            quiet = _scene.LastText.Atlas.GlyphsCached == cached ? quiet + 1 : 0;
        }

        _frame = 0;
        _framesRun = 0;
        _tooltipsOpened = 0;
    }
}
