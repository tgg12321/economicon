// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The <c>theme-switch</c> scene: the drawn table running as <see cref="DrawnTableLoad"/> runs it, over a line
/// of text filled again every frame, while the look and the language of the whole screen are switched again and
/// again (work/m5-themes-text/goal.md, <c>Performance</c>). A switch is the engine's own from start to end: the
/// load runs in the background, the frames after it warm the glyphs the new look draws, and one frame then
/// restyles, rewords and lays out everything.
/// </summary>
/// <remarks>
/// The first switch is the one that warms: the atlas keeps both looks' glyphs from then on, so each later
/// switch measures the load, the restyling and the full layout alone.
/// </remarks>
internal sealed partial class ThemeSwitchLoad : IDisposable
{
    // The most frames a warming may take before a switch goes ahead without the rest, as the hosted switch's
    // own test has it (GameHostTests.ThemeSwitch.cs).
    private const int MostFramesAWarmingTakes = 60;

    // Setup frames: the first look is put in use and drawn until this many in a row rasterized nothing new.
    private const int QuietFramesThatFillTheAtlas = 8;
    private const int MostSetupFrames = 256;

    // Where the line's number starts, so it has as many digits in every frame: a text widget takes a longer
    // glyph buffer the first time its text is a character longer, which is no cost of a switch.
    private const long FirstNumberOfTheLine = 100_000;

    private static readonly TimeSpan LongestLoad = TimeSpan.FromSeconds(30);

    private readonly UiScene _scene;
    private readonly SwitchLoadPack _pack;
    private readonly PresentationSwitch _switching;
    private readonly TableLoad _load;
    private readonly int _line;
    private readonly TextWidget _lineText;
    private readonly TableWidget _table;
    private readonly SwitchLoadView _view = new();
    private readonly BoundValues<SwitchLoadView> _bound;
    private readonly int _frameThread = Environment.CurrentManagedThreadId;
    private readonly int _warmUpFrames;
    private readonly int _switchEveryFrames;
    private readonly int _switches;

    private PresentationSet? _drawnWith;
    private int _font = UiScene.Font;
    private IFontFace _face;
    private long _frame;

    // No switch is due until the setup frames are over.
    private long _nextSwitchAt = long.MaxValue;

    private ThemeSwitchLoad(
        TableLoadSize size, int warmUpFrames, int measuredFrames, int sortEveryFrames, int switchEveryFrames)
    {
        _warmUpFrames = warmUpFrames;
        _switchEveryFrames = switchEveryFrames;
        _switches = measuredFrames / switchEveryFrames;
        _scene = UiScene.Of(
            "theme-switch", size.AreaWidth, size.AreaHeight, DrawnTableLoad.SpritesFor(size), UiScene.NoLines);
        try
        {
            var logger = _scene.Log.CreateLogger("theme-switch");
            _pack = new SwitchLoadPack(_scene.Fonts, logger);
            _switching = new PresentationSwitch(
                _pack.Texts, _scene.Fonts, _scene.Glyphs, MostFramesAWarmingTakes, logger);
            _load = new TableLoad(
                TimeProvider.System, size, _scene.Face, warmUpFrames, measuredFrames, sortEveryFrames);
            _face = _scene.Face;
            _table = _load.Tree.StateOf<TableWidget>(_load.Tree.WidgetOf("table"));
            _bound = new BoundValues<SwitchLoadView>(_view);
            _line = AddTheLine();
            _lineText = _load.Tree.StateOf<TextWidget>(_line);
            DrawTheFirstLook();
        }
        catch
        {
            _pack?.Dispose();
            _scene.Dispose();
            throw;
        }
    }

    /// <summary>The scene at the shape goal.md names: the drawn table's own, at 2560 by 1440.</summary>
    internal static ThemeSwitchLoad Full(int warmUpFrames, int measuredFrames, int switchEveryFrames) =>
        new(TableLoadSize.Full, warmUpFrames, measuredFrames, TableLoad.SortEveryFrames, switchEveryFrames);

    /// <summary>The same scene over a smaller table in a smaller target, which is how the test suite runs it.</summary>
    internal static ThemeSwitchLoad AtSize(
        TableLoadSize size, int warmUpFrames, int measuredFrames, int sortEveryFrames, int switchEveryFrames) =>
        new(size, warmUpFrames, measuredFrames, sortEveryFrames, switchEveryFrames);

    /// <summary>
    /// Whether the pass still has a switch to start or to see on the screen. How many frames a background load
    /// takes is the machine's to say, so the window is held open until the last switch has been drawn.
    /// </summary>
    internal bool SwitchesAreLeft => _switchesDrawn < _switches && _switching.State != SwitchState.Refused;

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder => _scene.MeasuredUnder;

    /// <summary>The bytes the upload and glyph threads and the switches' loads have allocated so far.</summary>
    internal long BytesTheOtherThreadsAllocated =>
        _scene.BytesTheOtherThreadsAllocated + Interlocked.Read(ref _bytesTheLoadsAllocated);

    /// <summary>One frame of the scene as a bench row times it (<see cref="UiScene.FrameTick"/>).</summary>
    internal Action<long> FrameTick(TimeProvider time) => _scene.FrameTick(RunTick, time);

    /// <inheritdoc cref="UiScene.SavePicture"/>
    internal string SavePicture(string path) => _scene.SavePicture(path);

    /// <summary>What happens between frames: rows change, the view scrolls a row and the line's number moves.</summary>
    internal void BeforeTick()
    {
        _bytesBefore = GC.GetAllocatedBytesForCurrentThread();
        _load.BeforeFrame(_frame);
        _view.Frame = FirstNumberOfTheLine + _frame;
    }

    /// <summary>
    /// One frame, in the order a game runs one: take the look and wording a switch has put in use, start the
    /// switch that is due, lay the screen out, draw it, and move the switch along.
    /// </summary>
    internal void RunTick()
    {
        var restyled = TakeWhateverSetIsInUse();
        var switching = restyled | StartTheSwitchThatIsDue();
        _linesFilled += _bound.Refresh(tick: -1);
        _load.RunFrame(_frame);
        _scene.DrawOneFrame(_load.DrawList, UiScale.One, _font);
        switching |= _switching.Advance();
        CountAFrameInAnotherFace(restyled);
        Count(switching);
        _frame++;
    }

    /// <summary>Waits out a load still running, which reads the pack, and releases everything.</summary>
    public void Dispose()
    {
        WaitForTheLoad();
        _pack.Dispose();
        _scene.Dispose();
    }

    // The line takes the last row's height, which leaves the table a row fewer than its buffers were sized
    // for: that row's runs and glyphs are more than the one run of the line needs.
    private int AddTheLine()
    {
        var text = new TextWidget(string.Empty, _scene.Face, pixelSize: 8);
        _bound.Says(text, _pack.Texts, SwitchLoadPack.Line);
        _bound.Fills(text, nameof(SwitchLoadView.Frame), _view.Whole);
        return _load.Tree.Add(
            WidgetTree.Root,
            _load.Tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Height = TableLoad.RowHeight },
            text);
    }

    private void DrawTheFirstLook()
    {
        Begin(number: 0);
        WaitForTheLoad();
        var quiet = 0;
        while (quiet < QuietFramesThatFillTheAtlas)
        {
            if (_frame >= MostSetupFrames)
            {
                throw new InvalidOperationException(FormattableString.Invariant(
                    $"The first look was still arriving after {_frame} frames: {_switching.State}."));
            }

            var cached = _scene.LastText.Atlas.GlyphsCached;
            BeforeTick();
            RunTick();
            _scene.FillTheAtlas(_load.DrawList, UiScale.One, _font);
            var changed = _drawnWith is null || _scene.LastText.Atlas.GlyphsCached != cached;
            quiet = changed ? 0 : quiet + 1;
        }

        _load.Restart();
        _frame = 0;
        _nextSwitchAt = _warmUpFrames;
        ForgetTheSetupFrames();
    }

    // The first switch falls on the first measured frame, and each later one a fixed count of frames after the
    // one before it, or as soon after that as the one before it is on the screen.
    private bool StartTheSwitchThatIsDue()
    {
        if (_frame < _nextSwitchAt || _switchesStarted == _switches || _switchesDrawn < _switchesStarted
            || _switching.State != SwitchState.Settled)
        {
            return false;
        }

        _switchesStarted++;
        _nextSwitchAt = _frame + _switchEveryFrames;
        Begin(_switchesStarted);
        return true;
    }

    private void Begin(int number)
    {
        var load = _pack.Switch(number);
        _switching.Begin(faults => Loaded(load, faults), UiScale.One, _load.Tree);
    }

    // What a game writes to put a new look and wording on the screen, before the frame draws anything: the
    // font the frames draw the screen in from now on, and the theme with that font's face, so the widgets lay
    // their text out in the font it is drawn in.
    private bool TakeWhateverSetIsInUse()
    {
        if (_switching.InUse is not { } set || ReferenceEquals(set, _drawnWith))
        {
            return false;
        }

        CountTheSwitchDrawn(_drawnWith, set);
        _drawnWith = set;
        _font = set.Art.FontOf(set.Theme.StyleOf(WidgetTree.Text, null));
        if (!_scene.Fonts.TryFace(_font, out var face))
        {
            throw new InvalidOperationException($"The font of '{set.Theme.Theme}' was put in use unread.");
        }

        _face = face;
        _load.Tree.Restyle(set.Theme, face);
        _linesFilled += _bound.Reword();
        return true;
    }

    private void WaitForTheLoad()
    {
        if (!SpinWait.SpinUntil(() => _switching.State != SwitchState.Loading, LongestLoad))
        {
            throw new InvalidOperationException("A switch's load never finished.");
        }
    }
}
