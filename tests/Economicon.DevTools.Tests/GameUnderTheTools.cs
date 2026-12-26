// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// A game with the tools over it, composed the way a game's program composes them: a host whose own bindings
/// the tools' pack and the game's pack were loaded into, a screen of the game's own that keeps drawing
/// underneath, and the tools handed to the host as its interface step.
/// </summary>
internal sealed class GameUnderTheTools : IDisposable
{
    /// <summary>The widget the game's own screen shows, which opening the tools must leave alone.</summary>
    private const string TheGamesOwnWidget = "sample:label";

    /// <summary>The tools' own widget that says what the run has answered, or that it has not yet.</summary>
    private const string TheTimeStrip = "economicon.devtools:time-state";

    private readonly JsonLinesLog _log;
    private readonly GameHost _host;
    private readonly WidgetTree _running = new();
    private readonly DevelopmentTools _tools;
    private readonly LoadedTools _loaded;
    private KeySet? _tookLastFrame;

    // The state the pump rewrites every frame, kept from the latest frame so a test can ask the tools what
    // they take of that same frame again without pumping another (InputState is one object, not one a frame).
    private InputState? _input;

    /// <summary>A started game with the tools closed over it and one frame of nothing already pumped.</summary>
    /// <param name="mods">Pack folders loaded after the tools' own, such as one that rebinds their key.</param>
    public GameUnderTheTools(params string[] mods)
        : this(new HeldClock(), mods)
    {
    }

    /// <summary>
    /// The same game over a clock of the caller's own, for a test of what a control clicked while a tick is in
    /// flight costs the frame thread.
    /// </summary>
    public GameUnderTheTools(TimeProvider clock, params string[] mods)
    {
        _log = new JsonLinesLog(Stream.Null, 0, Microsoft.Extensions.Logging.LogLevel.Information);
        try
        {
            _host = HostOfCountedTicks.Started(_log, clock, this.Ticks);
        }
        catch
        {
            _log.Dispose();
            this.Ticks.Dispose();
            throw;
        }

        try
        {
            var loaded = LoadedTools.Into(_host.Bindings, [TestPackFolder.GameBindings, .. mods]);
            Assert.That(loaded.Load.Errors, Is.Empty, loaded.Faults());
            _loaded = loaded;
            this.Time = new TimeControls(_host);
            this.Screen = new ToolsScreen(
                loaded.Screens,
                loaded.Themes,
                this.Time,
                this.Console.Run,
                this.Tunables.Change,
                new StateQueries(_host),
                inTheBackground: work => work());
            _tools = new DevelopmentTools(this.Screen, _host, LoadedTools.Face, LoadedTools.PixelSize);
            _host.InputStep = input =>
            {
                _input = input;
                var took = _tools.WhatTheToolsTook(input);
                _tookLastFrame = took.KeysTaken;
                return took;
            };
            TheGamesOwnScreen();

            // One frame of nothing, so no press a construction injected is still waiting to be pumped.
            _host.Injection.MoveMouse(0, 0, 0, 0);
            this.Frame();
        }
        catch
        {
            this.Dispose();
            throw;
        }
    }

    /// <summary>What keeps the run's ticks in flight while a test looks at a frame.</summary>
    public TicksKeptInFlight Ticks { get; } = new();

    /// <summary>The tools' screen itself, which the game's program hands to the host and to its frame.</summary>
    public ToolsScreen Screen { get; }

    /// <summary>The console a line typed into the tools is run by.</summary>
    public ConsoleOfKnownLines Console { get; } = new();

    /// <summary>The tunables the panel lists and submits changes to.</summary>
    public ListedTunables Tunables { get; } = new();

    /// <summary>An action the game's own pack binds to a key, which the tools must leave to the game.</summary>
    public static NamespacedId Walking => new("testpack.bindings:walk");

    /// <summary>
    /// An action the game's own pack binds to the left mouse button, which a click on one of the tools'
    /// widgets must not reach while they are open.
    /// </summary>
    public static NamespacedId Selecting => new("testpack.bindings:select");

    /// <summary>The time controls the tools' own buttons go through, which a test reads the pause off.</summary>
    public TimeControls Time { get; }

    /// <summary>The key the loaded packs bound opening the tools to, which no test names itself.</summary>
    public Key TheOpenKey =>
        _host.Bindings.TryKey(DevelopmentTools.OpenAction, out var key) ? key : Key.Unknown;

    /// <summary>The key the game's own pack bound <see cref="Walking"/> to, named by no test either.</summary>
    public Key TheGamesOwnKey => _host.Bindings.TryKey(Walking, out var key) ? key : Key.Unknown;

    /// <summary>The tick the host has published, which is what the tools' frame refreshes against.</summary>
    public long Tick => _host.Tick;

    /// <summary>What the frame this harness last pumped cost the thread that pumped it.</summary>
    public TimeSpan WhatTheLastFrameTook { get; private set; }

    public bool ToolsAreOpen => this.Screen.IsOpen;

    /// <summary>Whether the game's own screen still shows the widget it was built with.</summary>
    public bool TheRunningScreenStillShowsItsOwnWidget =>
        _running.WidgetOf(TheGamesOwnWidget) != WidgetTree.NoWidget
        && _running.IsShown(_running.WidgetOf(TheGamesOwnWidget));

    /// <summary>Presses one key, pumps the frame that answers it, and lets the key go again.</summary>
    public void Press(Key key)
    {
        _host.Injection.PressKey(key);
        this.Frame();
        _host.Injection.ReleaseKey(key);
    }

    /// <summary>
    /// Types <paramref name="text"/> as the system sends it, which is what reaches whatever holds the
    /// keyboard, and pumps the frame that answers it.
    /// </summary>
    public void Type(string text)
    {
        _host.Injection.TypeText(text);
        this.Frame();
    }

    /// <summary>
    /// Clicks the middle of the widget <paramref name="id"/> names with the real pointer: the button goes
    /// down and comes up inside the one frame this pumps, which is one click wherever it lands.
    /// </summary>
    public void ClickOn(string id)
    {
        var widget = this.Screen.Tree.WidgetOf(id);
        Assert.That(widget, Is.Not.EqualTo(WidgetTree.NoWidget), $"the tools' pack declares {id}");
        var box = this.Screen.Tree.PixelRectangleOf(widget);
        this.ClickAt(box.X + (box.Width / 2), box.Y + (box.Height / 2));
    }

    /// <summary>Clicks one point of the window with the real pointer, as <see cref="ClickOn"/> does.</summary>
    public void ClickAt(int x, int y)
    {
        _host.Injection.MoveMouse(x, y, 0, 0);
        _host.Injection.PressMouseButton(MouseButton.Left, x, y);
        _host.Injection.ReleaseMouseButton(MouseButton.Left, x, y);
        this.Frame();
    }

    /// <summary>
    /// Reads the tools' pack into the same libraries again and puts the screen built out of it on view, which
    /// is what a saved layout file does to open tools in mod-development mode. The build runs here rather than
    /// on a thread of the pool, so nothing is waited for.
    /// </summary>
    public void TheLayoutIsReadAgain()
    {
        var before = this.Screen.Tree;
        Assert.That(_loaded.ReadAgain().Errors, Is.Empty, "the layout read again");
        Assert.That(this.Screen.BuildItAgain(LoadedTools.Face, LoadedTools.PixelSize), Is.True, "the build ran");
        Assert.That(this.Screen.PutOnViewWhatWasBuiltAgain(), Is.True, "and one frame put it on view");
        Assert.That(this.Screen.Tree, Is.Not.SameAs(before), "another tree is on view");
        this.AQuietFrame();
    }

    /// <summary>What one of the tools' text widgets says, read out of the tree as an agent reads it.</summary>
    public string WhatIsShownIn(string id)
    {
        var widget = this.Screen.Tree.WidgetOf(id);
        Assert.That(widget, Is.Not.EqualTo(WidgetTree.NoWidget), $"the tools' pack declares {id}");
        return this.Screen.Tree.StateOf<TextWidget>(widget).Text;
    }

    /// <summary>What is standing in one of the tools' entry fields, as a person typing into it left it.</summary>
    public string WhatIsStandingIn(string id)
    {
        var widget = this.Screen.Tree.WidgetOf(id);
        Assert.That(widget, Is.Not.EqualTo(WidgetTree.NoWidget), $"the tools' pack declares {id}");
        return new string(this.Screen.Tree.StateOf<TextFieldWidget>(widget).Editable.Text);
    }

    /// <summary>
    /// What the tools take of the latest frame's input, asked again without pumping another frame: the step a
    /// host takes between the pump and resolving its own bindings, which is the whole of what a closed pair
    /// of tools costs a frame.
    /// </summary>
    public void WhatTheToolsTookThisFrame() =>
        _ = _tools.WhatTheToolsTook(_input ?? throw new InvalidOperationException("No frame was pumped."));

    /// <summary>Whether a bound action was pressed over the latest frame, as the host resolved it.</summary>
    public bool WasPressed(NamespacedId action) => _host.Bindings.Action(action).WasPressed;

    /// <summary>Whether the tools took that key over the latest frame.</summary>
    public bool TookLastFrame(Key key) => _tookLastFrame?.Contains(key) ?? false;

    /// <summary>
    /// Draws frames on until the time strip stops saying the run has not answered yet, which is what a game's
    /// own loop does and what an agent reading the panel sees: a time control is queued and the boundary it
    /// reaches is read by a later frame's refresh (<see cref="TimeControls"/>), so the frame a click landed in
    /// is not the frame its answer arrives in. Read off the strip the tools' own pack declares, so a test asks
    /// the tools what they show.
    /// </summary>
    public void FramesUntilTheRunHasAnswered() =>
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    this.AQuietFrame();
                    return !this.WhatIsShownIn(TheTimeStrip).Contains("Waiting", StringComparison.Ordinal);
                },
                60_000),
            Is.True,
            "the run answered the control the tools queued");

    public void Dispose()
    {
        // First, so a test that failed while it kept a tick in flight does not leave the host waiting for it.
        this.Ticks.LetThemEnd();
        _host?.Dispose();
        _log.Dispose();
        this.Ticks.Dispose();
    }

    /// <summary>Pumps one frame with nothing pressed, which leaves no key press standing in the input.</summary>
    internal void AQuietFrame()
    {
        _host.Injection.MoveMouse(0, 0, 0, 0);
        this.Frame();
    }

    // A screen built in code, as every screen outside the tools' pack is, laid out so that it is shown.
    private void TheGamesOwnScreen()
    {
        _running.Add(
            WidgetTree.Root,
            _running.KindFor(WidgetTree.Text),
            new WidgetLayout { Width = 200, Height = 24 },
            new TextWidget("The game", LoadedTools.Face, LoadedTools.PixelSize),
            styleClass: null,
            id: TheGamesOwnWidget);
        _running.LayOut(640, 480);
    }

    private void Frame()
    {
        var before = _host.Report.HostFrame;
        var started = Stopwatch.GetTimestamp();
        _host.NextFrame(default);

        // The game's own draw step, which is where a program writes what moved into the tools' widgets and
        // takes whatever the run has answered one of the time controls (DevelopmentToolsOverTheScene.Draw).
        // Inside the timing, so what a frame is said to have cost covers the whole of what the tools take.
        _ = this.Screen.Refresh(_host.Tick);
        this.WhatTheLastFrameTook = Stopwatch.GetElapsedTime(started);
        Assert.That(_host.Report.HostFrame, Is.GreaterThan(before), "the frame pumped");
    }
}
