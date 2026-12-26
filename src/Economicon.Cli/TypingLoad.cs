// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The <c>typing-load</c> scene: the screen of every widget kind <see cref="WidgetsLoad"/> walks the pointer
/// over (<see cref="WidgetPanels"/>), with a text field among its widgets, typed into and tabbed across by
/// the keyboard. Every frame the system reports one typed character and one press of the key the engine's
/// interface pack puts the next-widget move on; the character reaches whichever widget holds the keyboard
/// and the press moves the focus on, so the focus goes round every widget of the screen that takes it and
/// comes back to the field (goal.md, <c>Performance</c>).
/// </summary>
/// <remarks>
/// The keys come through the platform's own event pump rather than straight into the screen, so what a frame
/// costs here is answering the keyboard the whole way round: the frame's ordered event buffer, the bindings
/// the pack declared, the field's text and the layout and draw that follow.
/// </remarks>
public sealed partial class TypingLoad : IDisposable
{
    /// <summary>The widgets the screen holds at the shape the budget was measured on, the field among them.</summary>
    public const int Widgets = 2_000;

    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    public const int SceneHeight = 1_440;

    // One character a frame, taken in turn, so no frame is answered by a layout the frame before it had
    // already built: a field whose text did not change lays nothing out again.
    private static readonly string[] Characters = ["a", "b"];

    // What the field can put in a frame's draw list: its face, the selection behind the characters it covers
    // and the caret standing in it, one run of its text, and the characters that run can hold.
    private const int QuadsOfTheField = 3;
    private const int GlyphRunsOfTheField = 1;

    // The four edges WidgetTree draws round the widget holding the keyboard.
    private const int EdgesOfTheFocusMark = 4;

    // Filling the atlas: a frame draws every panel, so the characters arrive in the first frames, and the
    // fill is judged done once that many frames in a row rasterized nothing new.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the fill may take before the scene gives up, well above what it has needed.
    private const int MostFramesFillingTheAtlas = 256;

    private readonly UiScene _scene;
    private readonly WidgetTree _tree;
    private readonly WidgetPanels _panels;
    private readonly UiDrawList _list;
    private readonly InputBindings _bindings;
    private readonly TextFieldWidget _field;
    private readonly int _fieldWidget;
    private readonly int _widthInPixels;
    private readonly int _heightInPixels;

    // The key the loaded pack puts the next-widget move on, read once with the pack rather than per frame:
    // looking one up asserts nothing here, but it reaches the pack's table, which a frame has no business in.
    private readonly Key _focusTheNextOn;

    private long _frame;
    private long _framesRun;
    private long _charactersTyped;
    private long _charactersTheFieldTook;
    private long _focusMoves;
    private int _eventsReceived;
    private int _eventsDropped;

    private TypingLoad(string name, int widgets, int widthInPixels, int heightInPixels)
    {
        // One of the screen's widgets is the field, so the panels are built with one fewer and the screen
        // holds exactly the count the budget names.
        ArgumentOutOfRangeException.ThrowIfLessThan(
            widgets, WidgetPanels.SmallestScene + 1, nameof(widgets));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightInPixels);

        _widthInPixels = widthInPixels;
        _heightInPixels = heightInPixels;
        _bindings = InterfaceKeys.Loaded();
        _focusTheNextOn = TheKeyBoundTo(NavigationAction.FocusTheNext);

        var panels = WidgetPanels.PanelsThatFit(widgets - 1);
        var extraLabels = widgets - 1 - WidgetPanels.WidgetsOf(panels);
        _scene = UiScene.Of(
            name, widthInPixels, heightInPixels, SpritesOf(panels, extraLabels), UiScene.NoLines);
        try
        {
            (_tree, _panels, _field, _fieldWidget, _list) =
                TheScreen(_scene, widgets - 1, widthInPixels, panels, extraLabels);
            _tree.LayOut(widthInPixels, heightInPixels);
            FocusStops = CountTheFocusStops();
            FillTheAtlas();
        }
        catch
        {
            _scene.Dispose();
            throw;
        }
    }

    /// <summary>The scene at the shape goal.md's budget names (goal.md, <c>Performance</c>).</summary>
    public static TypingLoad Full() => new("typing-load", Widgets, SceneWidth, SceneHeight);

    /// <summary>
    /// The same scene with fewer widgets in a smaller target, which is how the test suite runs it: the same
    /// panels, the same field and the same walk of the keyboard, through the same code.
    /// </summary>
    public static TypingLoad AtSize(int widgets, int areaWidth, int areaHeight) =>
        new("typing-load-small", widgets, areaWidth, areaHeight);

    /// <summary>The GPU the scene drew on, as SDL names it.</summary>
    public string? GpuBackend => _scene.GpuBackend;

    /// <summary>The GPU device the scene drew on, as SDL names it.</summary>
    public string? GpuDevice => _scene.GpuDevice;

    /// <summary>The widgets the screen holds, the root and the field among them.</summary>
    public int WidgetCount => _tree.Count;

    /// <summary>The panels of every widget kind the screen holds beside the field.</summary>
    public int Panels => _panels.Panels;

    /// <summary>
    /// The widgets of the screen that take the keyboard, which is how many frames of the walk one lap of the
    /// focus round the screen takes. Counted once, after the screen's first layout.
    /// </summary>
    public int FocusStops { get; }

    /// <summary>The characters the system has reported to the scene, one a frame.</summary>
    public long CharactersTyped => _charactersTyped;

    /// <summary>The characters of those that reached the field, which are the frames it held the keyboard.</summary>
    public long CharactersTheFieldTook => _charactersTheFieldTook;

    /// <summary>The frames whose press moved the keyboard from one widget of the screen to another.</summary>
    public long FocusMoves => _focusMoves;

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    public int UiDrawCalls => _scene.UiDrawCalls;

    /// <summary>The bytes the upload and glyph threads have allocated since the scene started.</summary>
    public long BytesTheOtherThreadsAllocated => _scene.BytesTheOtherThreadsAllocated;

    /// <summary>
    /// What happens between frames and is not measured as part of one: the system is told to report a typed
    /// character and a press of the next-widget key, which the frame itself then takes off the queue.
    /// </summary>
    public void BeforeTick()
    {
        _scene.Injection.TypeText(Characters[(int)(_frame % Characters.Length)]);
        _scene.Injection.PressKey(_focusTheNextOn);
    }

    /// <summary>
    /// One frame: the keyboard is pumped and replayed into the screen, which is laid out, written to a draw
    /// list and drawn. The keyboard comes first because a response belongs in the first frame begun after the
    /// event (goal.md, <c>Decisions already made</c>).
    /// </summary>
    public void RunTick()
    {
        _scene.Keyboard.NextFrame();
        TellTheScreenWhatTheKeyboardDid();
        _tree.LayOut(_widthInPixels, _heightInPixels);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        _scene.DrawOneFrame(_list, UiScale.One);

        // The key goes up once the frame it was pressed in has answered it, as a player's finger does. A
        // release is no event of the frame's buffer, so the next frame pays nothing for it.
        _scene.Injection.ReleaseKey(_focusTheNextOn);
        _frame++;
        _framesRun++;
    }

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder => _scene.MeasuredUnder;

    /// <summary>One frame of the scene as a bench row times it (<see cref="UiScene.FrameTick"/>).</summary>
    internal Action<long> FrameTick(TimeProvider time) => _scene.FrameTick(RunTick, time);

    /// <summary>Releases the scene's GPU objects and shuts SDL down.</summary>
    public void Dispose() => _scene.Dispose();

    // The frame's keyboard, event by event in the order it happened: text the system made of the keys goes
    // into whatever is being typed in, and the press is looked up in the bindings and told to the screen as
    // the navigation move it names. Nothing here names a key: which key does what is the pack's to say.
    private void TellTheScreenWhatTheKeyboardDid()
    {
        var input = _scene.Keyboard.Input;
        _eventsReceived = input.EventCount;
        _eventsDropped = input.EventsDropped;
        for (var at = 0; at < input.EventCount; at++)
        {
            var happened = input.EventAt(at);
            if (happened.Kind == InputEventKind.TypedText)
            {
                _charactersTyped += happened.Text.Length;
                if (_tree.Type(happened.Text) != WidgetTree.NoWidget)
                {
                    _charactersTheFieldTook += happened.Text.Length;
                }
            }
            else if (_bindings.TryAction(happened.Key, input, out var action)
                && NavigationActions.TryOf(action, out var navigation)
                && _tree.Navigate(navigation) != WidgetTree.NoWidget)
            {
                _focusMoves++;
            }
        }
    }

    // Everything a frame of the screen draws, which is what the renderer holds room for: the panels, and
    // beside them the field's own quads, the characters it can hold and the mark round whatever holds the
    // keyboard.
    private static int SpritesOf(int panels, int extraLabels) =>
        WidgetPanels.SpritesOf(panels, extraLabels) + QuadsOfTheField + EdgesOfTheFocusMark
            + EditableText.MostCharactersAFieldHolds;

    // The screen itself: the panels of every widget kind, with the field added inside the last of them, and
    // the draw list a frame of the whole screen is written into.
    private static (WidgetTree Tree, WidgetPanels Panels, TextFieldWidget Field, int FieldWidget, UiDrawList List)
        TheScreen(UiScene scene, int widgets, int widthInPixels, int panels, int extraLabels)
    {
        var tree = new WidgetTree();
        var field = new TextFieldWidget(scene.Face, WidgetPanels.PixelSize);
        var fieldWidget = WidgetTree.NoWidget;
        var built = new WidgetPanels(
            tree,
            scene.Face,
            widgets,
            widthInPixels,
            (screen, column) => fieldWidget = screen.Add(
                column,
                screen.KindFor(WidgetTree.TextField),
                new WidgetLayout { Height = WidgetPanels.LabelHeight },
                field,
                id: "typed-field"));
        var list = new UiDrawList(
            new DrawQuad[WidgetPanels.QuadsOf(panels) + QuadsOfTheField + EdgesOfTheFocusMark],
            new DrawGlyphRun[WidgetPanels.GlyphRunsOf(panels, extraLabels) + GlyphRunsOfTheField],
            new LaidOutGlyph[
                WidgetPanels.GlyphsOf(panels, extraLabels) + EditableText.MostCharactersAFieldHolds]);
        return (tree, built, field, fieldWidget, list);
    }

    // How many widgets of the screen take the keyboard, walked once with the same move the frames use. The
    // walk leaves the keyboard back on the field, which is where a run begins.
    private int CountTheFocusStops()
    {
        _tree.Focus(_fieldWidget);
        for (var stops = 1; stops <= _tree.Count; stops++)
        {
            _tree.FocusTheNext();
            if (_tree.Focused == _fieldWidget)
            {
                return stops;
            }
        }

        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"The focus never came back to the field over {_tree.Count} moves, so the screen's widgets do not make one ring."));
    }

    private Key TheKeyBoundTo(NavigationAction action)
    {
        var id = NavigationActions.IdOf(action);
        if (!_bindings.TryKey(id, out var key))
        {
            throw new InvalidOperationException(
                $"The engine's interface pack binds no key to {id}, so the scene has no way to move the focus.");
        }

        return key;
    }

    // Every character the screen draws reaches the atlas and the GPU before the first frame a caller runs, so
    // no frame of the pass rasterizes, uploads or allocates for a character it has not seen. The fill runs
    // the walk itself, so the field's own characters arrive with the labels around them.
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
            BeforeTick();
            RunTick();
            _scene.FillTheAtlas(_list, UiScale.One);
            quiet = _scene.LastText.Atlas.GlyphsCached == cached ? quiet + 1 : 0;
        }

        // A run starts on an empty field holding the keyboard, whatever the fill typed and wherever it left
        // the focus, so what a caller's own frames do to the screen is theirs alone.
        _field.Editable.Show(string.Empty);
        _tree.Focus(_fieldWidget);
        _frame = 0;
        _framesRun = 0;
        _charactersTyped = 0;
        _charactersTheFieldTook = 0;
        _focusMoves = 0;
    }
}
