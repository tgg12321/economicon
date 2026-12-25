// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod.Presentation;

namespace Economicon.Host.Tests;

/// <summary>
/// A running host with one screen of widgets in front of it, drawn to an offscreen device: the whole of what
/// a game writes to put an interface on screen and answer the pointer and the keyboard with it. The host's
/// one input step reports the pointer to the screen and replays the frame's ordered key events through the
/// bindings the engine's navigation pack declared, before anything else sees the frame's input, and the
/// host's one view lays the screen out, writes its draw list and draws it, marking the frame as a response
/// whenever what it drew is not what the frame before drew.
/// </summary>
/// <remarks>
/// The glyph atlas is left empty on purpose: every answer these tests are about is a quad's colour or where
/// a quad is, so a frame asks for its glyphs and draws none, and a pixel read back is a pixel of the quads
/// alone.
/// </remarks>
internal sealed class WidgetScreen : IDisposable
{
    /// <summary>The screen's width and height, which is small enough to stay well inside a fast test.</summary>
    public const int Pixels = 32;

    private const int Font = 0;
    private const int AtlasPageSize = 64;
    private const int GlyphPixelBudget = 4 * 1024;
    private const int MostQuads = 64;
    private const int MostGlyphRuns = 32;
    private const int MostGlyphs = 256;

    // Frames of nothing before a measurement, so the device has everything it needs and a picture read back
    // differs from the one before it because the screen answered and for no other reason.
    private const int SettlingFrames = 3;

    // How long a screen may go on leaving something out because its texture is still on its way to the GPU:
    // a machine that draws in software took more than the settling frames to carry the one the boxes are
    // drawn from, and read a black picture. Only a texture that never arrives waits this out.
    private static readonly TimeSpan TexturesGiveUpAfter = TimeSpan.FromSeconds(30);

    private readonly JsonLinesLog _log = new(Stream.Null, world: 0, LogLevel.Warning);

    // The keys the screen used over a frame and whether a field is being typed in, which is the whole of
    // what a game tells the host about the keyboard: the set is kept and cleared each frame, as TakenInput
    // asks of whoever fills it.
    private readonly KeySet _keysTaken = new();
    private readonly PackSet _packs;
    private readonly GameHost _host;
    private readonly WidgetTree _tree = new(WarmthBarType.RegisteredBesideTheEngineKinds());
    private readonly UiDrawList _list = new(
        new DrawQuad[MostQuads], new DrawGlyphRun[MostGlyphRuns], new LaidOutGlyph[MostGlyphs]);

    private readonly byte[] _pixels = new byte[Pixels * Pixels * OffscreenTarget.BytesPerPixel];
    private readonly DrawQuad[] _drawnLastFrame = new DrawQuad[MostQuads];
    private readonly GlyphAtlas _atlas = new(AtlasPageSize, pageCount: 1, padding: 1);
    private readonly FontLibrary _fonts;
    private readonly GlyphSupply _glyphs;

    // The key the loaded pack puts the next-widget move on, read once with the pack rather than per frame:
    // looking one up asserts, and an assertion allocates whatever the frame it is measured in does.
    private readonly Key _moveTheFocusOn;

    private TextDrawer? _text;
    private UiDrawer? _drawer;
    private int _drawnLastFrameCount = -1;
    private int _atMilliseconds;
    private UiFrameReport _frame;
    private int _spritesSkipped;

    /// <summary>
    /// A host showing the screen <paramref name="build"/> puts in the tree, which answers the widget the
    /// test is about.
    /// </summary>
    public WidgetScreen(Func<WidgetTree, int> build)
    {
        _packs = PackSet.Open([TheEnginesNavigationPack]);
        _host = new GameHost(
            _log,
            new RendererSettings(2, MostQuads + MostGlyphs, RendererSettings.DefaultUploadBytesPerFrame),
            Pixels,
            Pixels);
        try
        {
            _fonts = BoxFonts.Ready(_log.CreateLogger("engine:text"), face: new FixedAdvanceFontFace());
            _glyphs = new GlyphSupply(
                _atlas, _fonts, GlyphPixelBudget, _log.CreateLogger("engine:text"));
            LoadTheNavigationKeys();
            _moveTheFocusOn = TheKeyBoundTo(NavigationActions.IdOf(NavigationAction.FocusTheNext));
            Widget = build(_tree);
            _tree.LayOut(Pixels, Pixels);
            _host.InputStep = ReportThePointerAndTheKeyboard;
            _host.OpenView(new NamespacedId("test:widgets"), Draw);

            // The pointer starts in the furthest corner, so a test that puts it on a widget is what first
            // hovers that widget rather than the zero the window reports before any mouse has moved.
            _host.Injection.MoveMouse(Pixels - 1, Pixels - 1, 0, 0);
        }
        catch
        {
            _host.Dispose();
            _packs.Dispose();
            _log.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The pack the engine's navigation keys ship in, copied beside the test as a game's load order holds it.
    /// </summary>
    private static string TheEnginesNavigationPack =>
        Path.Combine(AppContext.BaseDirectory, "packs", "economicon.ui");

    /// <summary>The widget the test is about, as the screen's builder named it.</summary>
    public int Widget { get; }

    /// <summary>The screen itself, for a widget whose state is read against the tree it sits in.</summary>
    public WidgetTree Tree => _tree;

    /// <summary>The clipboard the screen's copying, cutting and pasting go through, never the PC's own.</summary>
    public InMemoryClipboard Clipboard { get; } = new();

    /// <summary>Whether the host has asked the system for text, which an offscreen host never has.</summary>
    public bool TextInputStarted => _host.TextInputStarted;

    /// <summary>
    /// The modifier key a machine's own shortcuts are on: Command on macOS, Control everywhere else, which
    /// is the one key a binding naming the shortcut modifier answers to.
    /// </summary>
    public static Key TheShortcutKey => OperatingSystem.IsMacOS() ? Key.LeftGui : Key.LeftControl;

    /// <summary>What the last frame of interface cost, as JSON.</summary>
    public string FrameJson()
    {
        using var json = new MemoryStream();
        UiFrameReportJson.Write(_frame, json);
        return Encoding.UTF8.GetString(json.ToArray());
    }

    /// <summary>
    /// Frames of nothing, until one drew everything it was given, so what the next frame changes is the test's
    /// own doing.
    /// </summary>
    public void Settle()
    {
        for (var frame = 0; frame < SettlingFrames; frame++)
        {
            Frame();
        }

        var everythingDrawn = _spritesSkipped == 0 || SpinWait.SpinUntil(
            () =>
            {
                Frame();
                return _spritesSkipped == 0;
            },
            TexturesGiveUpAfter);
        Assert.That(everythingDrawn, Is.True, "every texture of the screen reached the GPU");
    }

    /// <summary>The colour of one pixel of the last picture the host submitted.</summary>
    public Rgba ColourAt(int x, int y)
    {
        var at = ((y * Pixels) + x) * OffscreenTarget.BytesPerPixel;
        return new Rgba(_pixels[at], _pixels[at + 1], _pixels[at + 2], _pixels[at + 3]);
    }

    /// <summary>Puts the pointer somewhere over the screen and pumps the one frame that answers it.</summary>
    public void MoveTo(int x, int y)
    {
        _host.Injection.MoveMouse(x, y, 0, 0);
        Frame();
    }

    /// <summary>Holds the pointer down where it is put, and pumps the one frame that answers it.</summary>
    public void PressAt(int x, int y)
    {
        _host.Injection.MoveMouse(x, y, 0, 0);
        _host.Injection.PressMouseButton(MouseButton.Left, x, y);
        Frame();
    }

    /// <summary>
    /// A whole click inside one frame: the button goes down and comes up again before the frame is pumped,
    /// which is the one frame that can show the answer to it.
    /// </summary>
    public void ClickAt(int x, int y)
    {
        _host.Injection.MoveMouse(x, y, 0, 0);
        _host.Injection.PressMouseButton(MouseButton.Left, x, y);
        _host.Injection.ReleaseMouseButton(MouseButton.Left, x, y);
        Frame();
    }

    /// <summary>
    /// Presses the key the loaded bindings put a navigation action on, holding <paramref name="alsoHeld"/>
    /// down with it, and pumps the one frame that answers it. The key is read off the bindings, so a pack
    /// that moved the action onto another key moves this with it.
    /// </summary>
    public void PressTheKeyBoundTo(NavigationAction action, params Key[] alsoHeld)
    {
        ArgumentNullException.ThrowIfNull(alsoHeld);

        PressAndRelease(TheKeyBoundTo(NavigationActions.IdOf(action)), alsoHeld);
    }

    /// <summary>
    /// Holds that key down: the press and <paramref name="repeats"/> of the system's own repeats of it, all
    /// inside one frame, which is what a player holding an arrow sends. The key is left down.
    /// </summary>
    public void HoldTheKeyBoundTo(NavigationAction action, int repeats)
    {
        _host.Injection.PressKey(TheKeyBoundTo(NavigationActions.IdOf(action)));
        PumpTheRepeats(action, repeats);
    }

    /// <summary>
    /// A later frame of repeats of a key <see cref="HoldTheKeyBoundTo"/> left down, which is what the second
    /// and every later frame of a held key looks like: repeats and no press.
    /// </summary>
    public void RepeatTheHeldKeyBoundTo(NavigationAction action, int repeats) =>
        PumpTheRepeats(action, repeats);

    /// <summary>
    /// Presses the key the loaded bindings put an editing action on, together with whatever modifiers that
    /// binding names, and pumps the one frame that answers it.
    /// </summary>
    public void PressTheKeyBoundTo(EditAction action, params Key[] alsoHeld)
    {
        ArgumentNullException.ThrowIfNull(alsoHeld);

        PressAndRelease(TheKeyBoundTo(EditActions.IdOf(action)), alsoHeld);
    }

    /// <summary>
    /// Types text, as the system does once it has made characters of the player's keys, and pumps the one
    /// frame that answers it. Nothing here presses a key: a letter comes from the system and never from the
    /// name of a key (goal.md, <i>Decisions already made</i>).
    /// </summary>
    public void Type(string text)
    {
        _host.Injection.TypeText(text);
        Frame();
    }

    /// <summary>
    /// Injects what an input method has composed so far, and pumps the one frame that answers it.
    /// </summary>
    /// <param name="text">The composition, which replaces whatever the method last composed.</param>
    /// <param name="caret">Where in it new typing goes, or -1 for a method that said nothing.</param>
    public void Compose(string text, int caret = -1)
    {
        _host.Injection.ComposeText(text, caret, replaced: -1);
        Frame();
    }

    /// <summary>
    /// Which column the caret stands in, in the last picture the host submitted, or -1 where no caret is
    /// drawn. The atlas is left empty on purpose, so the caret's own colour is in the picture nowhere else.
    /// </summary>
    public int CaretColumn(int y)
    {
        for (var x = 0; x < Pixels; x++)
        {
            if (ColourAt(x, y) == NeutralLook.Caret)
            {
                return x;
            }
        }

        return -1;
    }

    /// <summary>
    /// Presses a key the navigation pack binds nothing to, and pumps the frame that answers it: the screen
    /// must leave the keyboard where it was rather than navigate by whatever key arrives.
    /// </summary>
    public void PressAKeyNothingNavigatesBy()
    {
        _host.Injection.PressKey(Key.F13);
        Frame();
        _host.Injection.ReleaseKey(Key.F13);
    }

    /// <summary>Turns the wheel where the pointer is put, and pumps the one frame that answers it.</summary>
    public void ScrollAt(int x, int y, int notches)
    {
        _host.Injection.MoveMouse(x, y, 0, 0);
        _host.Injection.ScrollWheel(0, notches);
        Frame();
    }

    /// <summary>
    /// Pumps one frame at a later time with the pointer where it already is, which is how a screen is told
    /// that the pointer has rested: the frames carry the clock, so a test sets it by naming the time.
    /// </summary>
    public void WaitOnTheSpotFor(int milliseconds)
    {
        _atMilliseconds += milliseconds;
        Frame();
    }

    /// <summary>Whether a tooltip of this screen is open as the last frame left it.</summary>
    public bool IsOpen(TooltipWidget tooltip)
    {
        ArgumentNullException.ThrowIfNull(tooltip);

        return tooltip.IsOpen(_tree, NeutralLook.TooltipDelay);
    }

    /// <summary>Whether the host counted the last frame as one a press was pumped in.</summary>
    public bool PumpedFrameWasTheLastOne => _host.Report.PumpedFrame == _host.Report.HostFrame;

    /// <summary>
    /// One frame of typing and a move of the focus, which is the frame the keyboard does its most work in:
    /// a character arrives, the focus goes round the screen, and every one of them is answered. The character
    /// alternates, so no frame is answered by a layout the frame before it had already cached.
    /// </summary>
    public void TypeAndMoveTheFocusOverAFrame(int run)
    {
        // The key is looked up before the measurement, not inside it: looking one up asserts, and an
        // assertion of its own allocates whatever the frame does.
        _host.Injection.TypeText(run % 2 == 0 ? "a" : "b");
        _host.Injection.PressKey(_moveTheFocusOn);
        _host.NextFrame(new Rgba(0, 0, 0, 255));
        _host.Injection.ReleaseKey(_moveTheFocusOn);
    }

    /// <summary>
    /// That the screen marked the last frame as its response, and that the host's report names that frame:
    /// the same frame the press was pumped in where one was, and a frame with nothing pumped in it where the
    /// pointer merely moved, rested or turned the wheel.
    /// </summary>
    public void AssertItRespondedInThePumpedFrame(bool withAPress)
    {
        Assert.That(
            _host.Report.ResponseFrame,
            Is.EqualTo(_host.Report.HostFrame),
            "the frame the screen responded in");
        Assert.That(
            _host.Report.PumpedFrame,
            Is.EqualTo(withAPress ? _host.Report.HostFrame : null),
            "the frame a press was pumped in");
    }

    private Key TheKeyBoundTo(NamespacedId action)
    {
        Assert.That(
            _host.Bindings.TryKey(action, out var key), Is.True, $"the loaded packs bind {action} to a key");
        return key;
    }

    private void PressAndRelease(Key key, Key[] alsoHeld)
    {
        foreach (var modifier in alsoHeld)
        {
            _host.Injection.PressKey(modifier);
        }

        _host.Injection.PressKey(key);
        Frame();
        _host.Injection.ReleaseKey(key);
        foreach (var modifier in alsoHeld)
        {
            _host.Injection.ReleaseKey(modifier);
        }
    }

    private void PumpTheRepeats(NavigationAction action, int repeats)
    {
        var key = TheKeyBoundTo(NavigationActions.IdOf(action));
        for (var repeat = 0; repeat < repeats; repeat++)
        {
            _host.Injection.RepeatKey(key);
        }

        Frame();
    }

    public void Dispose()
    {
        // The atlas pages are the host's renderer's textures, so they go before the host that owns it.
        _text?.Dispose();
        _host.Dispose();
        _packs.Dispose();
        _log.Dispose();
    }

    // Which button is the pointer's, how far its wheel turned and when the frame happened are the host's to
    // say, and this is the whole of what a game writes to put a screen in front of its own input.
    private TakenInput ReportThePointerAndTheKeyboard(InputState input)
    {
        _keysTaken.Clear();
        TellTheScreenWhatTheKeyboardDid(input);
        _tree.ReportPointer(
            new PointerFrame((int)input.MouseX, (int)input.MouseY)
            {
                WentDown = input.WasMouseButtonPressed(MouseButton.Left),
                WentUp = input.WasMouseButtonReleased(MouseButton.Left),
                IsDown = input.IsMouseButtonHeld(MouseButton.Left),
                WheelNotches = (int)input.WheelY,
                AtMilliseconds = _atMilliseconds,
            });
        return new TakenInput
        {
            PointerIsTaken = _tree.PointerIsTaken,
            KeysTaken = _keysTaken,
            TextIsBeingTyped = _tree.KeyboardIsTaken,
        };
    }

    // The frame's keyboard, event by event in the order it happened: text the system made of the keys goes
    // into whatever is being typed in, an input method's composition is shown there, and every press and
    // repeat is looked up in the bindings and told to the screen as the navigation move or the edit it names.
    // The repeats are the system's own, so the screen keeps no timer, and nothing here names a key: which key
    // does what is the pack's to say. A key the screen used goes into the set the host is told about, and a
    // field being typed in takes the whole keyboard, because every letter is then the field's.
    private void TellTheScreenWhatTheKeyboardDid(InputState input)
    {
        if (_tree.KeyboardIsTaken)
        {
            _keysTaken.AddEveryKey();
        }

        for (var at = 0; at < input.EventCount; at++)
        {
            var happened = input.EventAt(at);
            switch (happened.Kind)
            {
                case InputEventKind.TypedText:
                    _tree.Type(happened.Text);
                    break;
                case InputEventKind.Composition:
                    _tree.Compose(happened.Text, happened.CompositionCaret);
                    break;
                default:
                    TellTheScreenWhatAKeyDid(input, happened.Key);
                    break;
            }
        }
    }

    private void TellTheScreenWhatAKeyDid(InputState input, Key key)
    {
        if (!_host.Bindings.TryAction(key, input, out var action))
        {
            return;
        }

        if (NavigationActions.TryOf(action, out var navigation))
        {
            if (_tree.Navigate(navigation) != WidgetTree.NoWidget)
            {
                _keysTaken.Add(key);
            }
        }
        else if (EditActions.TryOf(action, out var edit) && _tree.Edit(edit, Clipboard) != WidgetTree.NoWidget)
        {
            _keysTaken.Add(key);
        }
    }

    private void LoadTheNavigationKeys()
    {
        var load = ContentLoad.Of(
            _packs,
            ModuleDefTypes.Of(new NavigationBindingsAlone()),
            new RuleValueCatalogue([]),
            _host.Bindings.Load);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
    }

    // One frame of the whole screen, as a game draws one: laid out, written and drawn, and reported as a
    // response when what it draws is not what the frame before it drew.
    private void Draw(ViewFrame frame)
    {
        _text ??= new TextDrawer(frame.Renderer, _glyphs);
        _drawer ??= new UiDrawer(frame.Renderer, _text);
        frame.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(Pixels, Pixels));
        _text.StartFrame();
        _tree.LayOut(Pixels, Pixels);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        _drawer.Draw(_list, UiScale.One, Font);
        if (WhatIsDrawnChanged())
        {
            frame.Respond();
        }

        RememberWhatWasDrawn();
    }

    // The frame's quads against the last frame's: a screen that answered the pointer draws a quad in another
    // colour or in another place, and one that answered nothing draws exactly what it drew before.
    private bool WhatIsDrawnChanged()
    {
        var quads = _list.Quads;
        return quads.Length != _drawnLastFrameCount
            || !quads.SequenceEqual(_drawnLastFrame.AsSpan(0, quads.Length));
    }

    private void RememberWhatWasDrawn()
    {
        _list.Quads.CopyTo(_drawnLastFrame);
        _drawnLastFrameCount = _list.Quads.Length;
    }

    private void Frame()
    {
        var before = _host.Report.HostFrame;
        var render = _host.NextFrame(new Rgba(0, 0, 0, 255));
        _host.WaitForFrame();
        Assert.That(_host.Report.HostFrame, Is.EqualTo(before + 1), "the frame pumped");
        _frame = UiFrameReport.Of(_tree, render.Passes[(int)RenderPass.Ui]);
        _spritesSkipped = render.SpritesSkipped;
        _host.ReadPixels(_pixels);
    }

    // A def type reaches a load only through a module, and this screen wants the binding def type and no
    // world at all behind it.
    private sealed class NavigationBindingsAlone : IModule
    {
        public NamespacedId Id => new("test:navigation-bindings-alone");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void RegisterDefTypes(DefTypeRegistry defTypes)
        {
            ArgumentNullException.ThrowIfNull(defTypes);
            defTypes.Add<InputBindingDef>(InputBindings.DefType, BindingMetadata.Default);
        }

        public void Register(ModuleBuilder builder)
        {
        }
    }
}
