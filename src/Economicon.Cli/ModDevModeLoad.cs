// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.HotReload;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The <c>mod-dev-mode</c> scene: a screen of the shape the sample screen has, drawn frame after frame out of
/// an unpacked pack folder, while an editor saves that pack's layout file, its theme file and its text file in
/// turn and each save travels the whole way mod-development mode carries it - the watcher, the read off the
/// frame thread, the swap and the screen built again - to the frame that draws it
/// (work/m5-mod-dev-mode/goal.md, <c>Performance</c>). What the row reports is the time between each write and
/// the frame that first showed it, against the 1 second the goal allows, and the slowest frame of the pass
/// against the 13.9 ms no frame of a drawn scene may pass.
/// </summary>
/// <remarks>
/// <para>
/// The wiring is the sample program's (<c>SampleScene.Run.PresentationReloadOverTheScene</c>): the game owns
/// the watcher, because the watcher's assembly reaches the simulation and no presentation project of the
/// engine may; the engine owns the coalescing of a save burst, the read, the swap and the build again. The
/// mode itself is the engine's own switch (<see cref="ModDevelopmentMode"/>), declared over a settings
/// registry of the scene's own and read once, where a game's program reads it.
/// </para>
/// <para>
/// The row with the mode off is the same screen drawn by the same frames with nothing of the mode composed:
/// no watch is made, no read is begun and no save is written, which is what a game that ships without the
/// mode runs. What it reports is its bytes a frame and the watches it started, which is none.
/// </para>
/// </remarks>
internal sealed partial class ModDevModeLoad : IDisposable
{
    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    internal const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    internal const int SceneHeight = 1_440;

    /// <summary>How tall the screen's text is drawn, in logical pixels.</summary>
    internal const int PixelSize = 8;

    /// <summary>The edits one pass saves: the layout file, the theme file and the text file, in that order.</summary>
    internal const int Edits = 3;

    /// <summary>What the layout file gives its label as the pass's first frames read it.</summary>
    internal const string TheLabelItWasReadWith = "the panel as the layout file had it";

    /// <summary>What the layout edit saves over that label, which a later frame then draws.</summary>
    internal const string TheLabelTheEditSaves = "the panel as the saved layout has it";

    /// <summary>What the text file words the said line as the pass's first frames read it.</summary>
    internal const string TheWordingItWasReadWith = "the wording as the text file had it";

    /// <summary>What the text edit words that line as, which a later frame then draws.</summary>
    internal const string TheWordingTheEditSaves = "the wording as the saved text file has it";

    // How many frames a warming may take before a new look goes on screen anyway, as the sample's own wiring
    // bounds it: a screen of this much text warms in a frame or two.
    private const int MostFramesAWarmingTakes = 120;

    // Filling the atlas: every character the screen shows arrives over the first frames, and the fill is
    // judged done once that many frames in a row rasterized nothing new.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the setup may take before the scene gives up, well above what it has needed.
    private const int MostSetupFrames = 256;

    private static readonly TimeSpan LongestRead = TimeSpan.FromSeconds(30);

    private readonly UiScene _scene;
    private readonly ModDevModeView _view = new();
    private readonly ThemeLibrary _themes = new();
    private readonly ScreenLibrary _screens;
    private readonly ViewModelType _viewType =
        ViewModelType.Of<ModDevModeView>(new NamespacedId(ModDevModeView.Id));
    private readonly TextLibrary _texts;
    private readonly PackSet _packs;
    private readonly UiDrawList _list = new(
        new DrawQuad[ModDevModePack.WidgetsOnTheTree],
        new DrawGlyphRun[ModDevModePack.WidgetsOnTheTree],
        new LaidOutGlyph[ModDevModePack.Glyphs]);
    private readonly NamespacedId _theme = new(ModDevModePack.Theme);
    private readonly NamespacedId _screen = new(ModDevModePack.Screen);
    private readonly int _widthInPixels;
    private readonly int _heightInPixels;
    private readonly int _warmUpFrames;
    private readonly int _frameThread = Environment.CurrentManagedThreadId;
    private readonly bool _modeIsOn;

    // Nothing of these is made with the mode off: a run that ships without the mode watches no folder, reads
    // no pack again and swaps nothing (work/m5-mod-dev-mode/goal.md, "Off means absent").
    private readonly PackWatch? _watch;
    private readonly PresentationSwitch? _switching;
    private readonly PresentationReload? _reload;
    private readonly ScreenReload? _screenReload;

    // Made by OpenTheScreen inside the constructor, and made again by every reload that reaches the screen:
    // a tree built again comes with bound values and bindings of its own (BoundValues).
    private BoundValues<ModDevModeView> _bound = null!;
    private ScreenBindings _bindings = null!;
    private WidgetTree _tree = null!;
    private long _frame;

    private ModDevModeLoad(
        bool modeIsOn,
        string folder,
        int widthInPixels,
        int heightInPixels,
        int warmUpFrames)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightInPixels);

        _widthInPixels = widthInPixels;
        _heightInPixels = heightInPixels;
        _warmUpFrames = warmUpFrames;
        _modeIsOn = TheModeIsOn(modeIsOn);
        (this.PackFolder, this.WrotePack) = BenchPackFixture.Written(
            folder,
            FolderPrefix,
            ModDevModePack.Files(TheLabelItWasReadWith, TheColourItWasReadWith, TheWordingItWasReadWith));

        _scene = UiScene.Of(
            modeIsOn ? "mod-dev-mode" : "mod-dev-mode-off",
            widthInPixels,
            heightInPixels,
            ModDevModePack.WidgetsOnTheTree + ModDevModePack.Glyphs,
            UiScene.NoLines);
        try
        {
            var logger = _scene.Log.CreateLogger("bench:mod-dev-mode");
            _texts = new TextLibrary(logger);
            _screens = TheScreens();
            _packs = PackSet.Open([this.PackFolder]);
            ReadThePack();
            OpenTheScreen();

            if (_modeIsOn)
            {
                _switching = TheSwitch(logger);
                _reload = TheReload(_switching);
                _screenReload = new ScreenReload(_screens, _screen, OnAThreadOfItsOwn);

                // Made last, so a scene that failed to build never leaves a watcher behind on its folder.
                _watch = PackWatch.Over(ModDevModePack.PackId, this.PackFolder, TimeProvider.System);
            }

            FillTheAtlas();
        }
        catch
        {
            Release();
            throw;
        }
    }

    /// <summary>The scene's own folder for the pack every pass of it reads and saves over.</summary>
    internal static string Folder => Path.Combine(Path.GetTempPath(), FolderPrefix);

    /// <summary>The colour the theme file gives the panel as the pass's first frames read it.</summary>
    internal static Rgba TheColourItWasReadWith => new(20, 24, 28, 255);

    /// <summary>The colour the theme edit saves, which a later frame then draws the panel in.</summary>
    internal static Rgba TheColourTheEditSaves => new(200, 60, 40, 255);

    /// <summary>The scene at the shape the goal's budget names: the screen at 2560 by 1440.</summary>
    internal static ModDevModeLoad Full(bool modeIsOn, int warmUpFrames) =>
        new(modeIsOn, Folder, SceneWidth, SceneHeight, warmUpFrames);

    /// <summary>
    /// The same scene in a window of the caller's and over a folder of the caller's, which is how the test
    /// suite runs it: the same pack, the same three saves, the same real watcher over a real folder and the
    /// same wiring, through the same code. What keeps such a test in the fast tier is the window and the
    /// frames, not a clock of its own: the watcher's own quiet window is what a save waits out, and a test
    /// that drove it would settle a burst the editor had not finished writing.
    /// </summary>
    internal static ModDevModeLoad AtSize(
        bool modeIsOn, string folder, int areaWidth, int areaHeight, int warmUpFrames) =>
        new(modeIsOn, folder, areaWidth, areaHeight, warmUpFrames);

    /// <summary>The folder this scene's pack is read from and saved into, its manifest at the top of it.</summary>
    internal string PackFolder { get; }

    /// <summary>
    /// Whether this pass had to write the pack rather than read the one already there, which costs a pass its
    /// first reads on a PC with a virus scanner in the path (<see cref="ScreenOpenUnderLoad.WrotePack"/>).
    /// </summary>
    internal bool WrotePack { get; }

    /// <summary>
    /// Whether the pass still has an edit to save or to see on the screen. How long the file system, the
    /// read and the warming take is the machine's to say, so the measured window is held open until the last
    /// save has been drawn.
    /// </summary>
    internal bool EditsAreLeft => _modeIsOn && _editsOnScreen < Edits;

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder => _scene.MeasuredUnder;

    /// <summary>The bytes the upload and glyph threads and the reads of the packs have allocated so far.</summary>
    internal long BytesTheOtherThreadsAllocated =>
        _scene.BytesTheOtherThreadsAllocated + Interlocked.Read(ref _bytesTheReloadsAllocated);

    /// <summary>One frame of the scene as a bench row times it (<see cref="UiScene.FrameTick"/>).</summary>
    internal Action<long> FrameTick(TimeProvider time) => _scene.FrameTick(RunTick, time);

    /// <inheritdoc cref="UiScene.SavePicture"/>
    internal string SavePicture(string path) => _scene.SavePicture(path);

    /// <summary>
    /// What happens between frames: the screen's readouts move on, and the editor saves the file that is due.
    /// A save is written here, where the bench times nothing, because a modder's editor writes it and not the
    /// game's own frame (<c>PresentationSuite.InputFrameScenario</c>).
    /// </summary>
    internal void BeforeTick()
    {
        _bytesBefore = GC.GetAllocatedBytesForCurrentThread();
        _view.Move(_frame);
        SaveTheEditThatIsDue();
    }

    /// <summary>
    /// One frame, in the order a game in mod-development mode runs one: take whatever the watcher has
    /// settled, start the read it is waiting for, move the switch along, put on view a screen the read built
    /// again, then lay the screen out and draw it.
    /// </summary>
    internal void RunTick()
    {
        // A frame counts as a frame of a reload while a save of this pass is on its way to the screen: the
        // read runs in the background over those frames, the warming over the last of them, and the frame
        // that swaps makes the screen's bindings. Every other frame of the pass - before the first save,
        // between two saves and after the last - is held to no byte at all (Faults).
        var saveIsOnItsWay = _editsSaved != _editsOnScreen;
        var reloaded = TakeWhateverWasSaved();
        _refreshed += _bound.Refresh(tick: -1);
        _tree.LayOut(_widthInPixels, _heightInPixels);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        _scene.DrawOneFrame(_list, UiScale.One, UiScene.Font);
        if (reloaded)
        {
            TakeWhateverTheEditInFlightReached();
        }

        Count(saveIsOnItsWay || reloaded);
        _frame++;
    }

    /// <summary>Waits out a read still running, puts the pack back as it was, and releases everything.</summary>
    public void Dispose()
    {
        WaitForTheRead();
        Release();
    }

    // The whole of what a game's program writes to have its look, its wording and its screens reload when a
    // modder saves a file (PresentationReloadOverTheScene.TakeWhateverWasSaved). Answers whether this frame
    // put a screen built again on view, which is the frame a save is first drawn in.
    private bool TakeWhateverWasSaved()
    {
        if (_reload is null)
        {
            return false;
        }

        while (_watch!.TryTakeEdit(out _))
        {
            _reload.SomethingWasSaved();
        }

        _readsBegun += _reload.BeginWhatIsDue(_theme, _texts.Language, UiScale.One) ? 1 : 0;
        if (_switching!.Advance())
        {
            _ = _screenReload!.Begin(_tree, _scene.Face, PixelSize);
        }

        if (_reload.TakeWhatTheReadLeft() && _reload.TheLastFault is { } fault)
        {
            _refusals++;
            _lastFault = fault;
        }

        return PutOnViewWhateverWasBuiltAgain();
    }

    // The tree the read built again, bound and restyled and drawn from now on: a fresh set of bound values
    // for it, because one keeps every widget ever bound through it (BoundValues), and the look the read
    // published, which is what the frames after this one are drawn in (ToolsScreen.PutOnViewWhatWasBuiltAgain).
    private bool PutOnViewWhateverWasBuiltAgain()
    {
        if (_screenReload is null || !_screenReload.IsWaitingToGoOnView)
        {
            return false;
        }

        _bound = new BoundValues<ModDevModeView>(_view);
        _bindings = TheBindings();
        _tree = _screenReload.PutOnViewWhatWasBuilt(_bindings)!;
        _tree.Restyle(_themes.Resolve(_theme));
        _screensBuiltAgain++;
        return true;
    }

    // Tolerant of what a half-built scene left unmade, as a scene holding SDL's process-wide state must be:
    // the watcher goes before the folder it watches is written again, and the pack set before the scene whose
    // log its parts write to.
    private void Release()
    {
        _watch?.Dispose();
        _packs?.Dispose();
        _scene?.Dispose();
    }
}
