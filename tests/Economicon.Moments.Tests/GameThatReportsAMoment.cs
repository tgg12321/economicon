// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Reports;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Moments.Tests;

/// <summary>
/// A game a moment can be reported from, composed the way a game's program composes it and through nothing
/// but the engine's public surface: a host with a started run, the report's own pack and the game's own pack
/// loaded into that host's bindings and into its screen and theme libraries, the run's reports bounded by
/// <see cref="MomentRequests"/>, the note box built out of what that load published, and
/// <see cref="MomentReporting"/> handed to the host as its interface step.
/// </summary>
internal sealed class GameThatReportsAMoment : IDisposable
{
    /// <summary>How large the window is where a test does not ask for a size of its own.</summary>
    private const int SmallWindow = 16;

    /// <summary>
    /// How many sprites a frame may hold where the box is drawn: one for each face of the box and one for
    /// each glyph of what it says, with room over. A frame that draws nothing is given one.
    /// </summary>
    private const int SpritesTheBoxDraws = 4_096;

    /// <summary>
    /// How many frames the glyphs the box asked for are given to reach the GPU before a fixture is taken
    /// down (<see cref="FramesUntilTheGlyphsAreAllOnTheGpu"/>). A box of text takes a pass or two of the
    /// rasterizer; this is many times that, and an atlas still carrying a write after it is the renderer's
    /// own refusal to answer for.
    /// </summary>
    private const int MostFramesTheGlyphsTake = 64;

    /// <summary>
    /// How long a test waits for a report to end before calling it a hang
    /// (<see cref="FramesUntilTheReportEnds"/>). A report takes milliseconds on a quiet PC; this is far past
    /// what one takes on a PC whose cores are mostly the owner's game's.
    /// </summary>
    private static readonly TimeSpan HowLongAReportMayTake = TimeSpan.FromSeconds(30);

    private readonly MemoryStream _written = new(new byte[1024 * 1024], 0, 1024 * 1024, writable: true, publiclyVisible: true);
    private readonly JsonLinesLog _log;
    private readonly GameHost _host;
    private readonly CountedTicks _ticks = new();

    // Read once, so a measured frame reads no id out of its text: a key's action is a namespaced id, and
    // making one splits its text in two (MomentReporting holds its own the same way).
    private readonly Key _theGamesOwnKey;

    private readonly TheBoxDrawn? _drawn;

    // Whether the simulation may answer the request for a copy of its world. Set, as a simulation that
    // answers is; reset by HoldTheWorldCopyBack, which is how a test makes a stage that never answers.
    private readonly ManualResetEventSlim _theWorldMayBeCopied = new(initialState: true);

    private int _worldsCopied;
    private InputState? _input;
    private float _mouseX;
    private float _mouseY;


    /// <summary>
    /// A started game whose reports go under <paramref name="reportsFolder"/>, within
    /// <paramref name="limits"/>, drawn in a window <paramref name="windowSize"/> pixels each way, its note
    /// box standing by <paramref name="clock"/> and drawn over its frames where <paramref name="drawTheBox"/>
    /// says so, with <paramref name="mods"/> loaded after the report's own pack.
    /// </summary>
    internal GameThatReportsAMoment(
        string reportsFolder,
        MomentReportLimits? limits = null,
        int windowSize = SmallWindow,
        MovingClock? clock = null,
        bool drawTheBox = false,
        params string[] mods)
    {
        var within = limits ?? new MomentReportLimits();
        this.RecentLog = within.NewRecentLog();
        _log = new JsonLinesLog(_written, world: 0, LogLevel.Information, linesPerTick: 64, this.RecentLog);
        try
        {
            _host = new GameHost(
                _log,
                new RendererSettings(
                    2,
                    drawTheBox ? SpritesTheBoxDraws : 1,
                    RendererSettings.DefaultUploadBytesPerFrame),
                windowSize,
                windowSize);
            _host.StartSimulation(
                1, 4, 1,
                _ => new SessionPort(_ticks.Advance, static (_, _, _) => 0, () => _ticks.Tick, static () => 0ul));
            // The game's own pack after the report's, as a game's load order holds it: the action it binds
            // is the one a report must leave to the game.
            var load = LoadedReportPack.Into(_host.Bindings, [TestPackFolder.GameBindings, .. mods]);
            Assert.That(load.Load.Errors, Is.Empty, load.Faults());
            this.Clock = clock ?? new MovingClock();

            // The font the box is measured in is the font it is drawn in, so the drawer is built before the
            // box: a test that looks at no pixels measures in a face that rasterizes nothing.
            _drawn = drawTheBox ? new TheBoxDrawn(_log) : null;
            this.Box = load.Box(
                this.Clock, _drawn?.Face, _drawn is null ? LoadedReportPack.PixelSize : TheBoxDrawn.PixelSize);
            this.Requests = new MomentRequests(reportsFolder, TimeProvider.System, within, this.RecentLog);
            this.Reporting = new MomentReporting(
                _host,
                this.Requests,
                this.Box,
                new RunFacts { Game = "the till 1.4.0", Packs = [new VersionedId("sample", "1.0.0")] },
                new MachineFacts { System = "a test machine" },
                this.CopyTheWorld,
                _log.CreateLogger("economicon.moments"));
            _host.InputStep = input =>
            {
                _input = input;
                return this.Reporting.WhatTheReportTook(input);
            };

            _theGamesOwnKey = this.TheGamesOwnKey;
            if (_drawn is { } drawn)
            {
                _host.OpenView(TheBoxDrawn.View, frame => drawn.Draw(frame, this.Box));
            }

            // One frame, so the window has a picture to take and no injected press is still waiting.
            this.Frame();
        }
        catch
        {
            this.Dispose();
            throw;
        }
    }

    /// <summary>The report surface itself, which the game's program hands to its host.</summary>
    internal MomentReporting Reporting { get; } = null!;

    /// <summary>The run's outstanding reports, which the game owns and the surface asks for one from.</summary>
    internal MomentRequests Requests { get; } = null!;

    /// <summary>The box the note is typed in, which the game's program builds and the report opens.</summary>
    internal NoteBox Box { get; } = null!;

    /// <summary>The clock the box's last word stands by, which a test moves to let it close.</summary>
    internal MovingClock Clock { get; } = null!;

    /// <summary>The ring the run's log appends to, which a report copies its recent lines out of.</summary>
    internal RecentLines RecentLog { get; } = null!;

    /// <summary>An action the game's own pack binds to a key, which a report must leave to the game.</summary>
    internal static NamespacedId Walking => new("testpack.bindings:walk");

    /// <summary>And one it binds to a mouse button, which a click on the box must leave to the game too.</summary>
    internal static NamespacedId Selecting => new("testpack.bindings:select");

    /// <summary>The key the loaded packs bound the report to, which no test names itself.</summary>
    internal Key TheReportKey =>
        _host.Bindings.TryKey(MomentReporting.ReportAction, out var key) ? key : Key.Unknown;

    /// <summary>The key the game's own pack bound <see cref="Walking"/> to, named by no test either.</summary>
    internal Key TheGamesOwnKey => _host.Bindings.TryKey(Walking, out var key) ? key : Key.Unknown;

    /// <summary>How many times the simulation has copied its world for a report.</summary>
    /// <remarks>Counted on the simulation's thread and read on the test's, so neither waits for the other.</remarks>
    internal int WorldsCopied => Volatile.Read(ref _worldsCopied);

    /// <summary>The host itself, for the few tests that drive its own pictures and focus.</summary>
    internal GameHost Host => _host;

    /// <summary>Pumps one frame, which is where the report surface reads the keyboard.</summary>
    internal void Frame()
    {
        var before = _host.Report.HostFrame;
        _host.NextFrame(default);

        // Between frames, as a game runs it off the thread that draws: the glyphs the frame just asked for
        // are rasterized and their atlas pages carried over, so the frame after this one has them.
        _ = _drawn?.SendGlyphsToTheGpu();
        Assert.That(_host.Report.HostFrame, Is.GreaterThan(before), "the frame pumped");
    }

    /// <summary>
    /// Sends <paramref name="text"/> the way the system sends what was typed, and pumps the frame that
    /// answers it. Nothing here presses a key: typed text is its own kind of event (<see cref="InputEvent"/>)
    /// and a window that never asked for text is sent none, which is what the box has to have asked for.
    /// </summary>
    internal void Type(string text)
    {
        _host.Injection.TypeText(text);
        this.Frame();
    }

    /// <summary>
    /// Clicks one of the box's controls by its widget ID and pumps the frame the report reads it on, which
    /// is the step a game's own frame takes with the widget the pointer landed on.
    /// </summary>
    internal void ClickTheBoxsControl(string id)
    {
        Assert.That(this.Box.ClickAndGiveWhatIsBound(id), Is.EqualTo(InputRefusal.None), id);
        this.Frame();
    }

    /// <summary>
    /// Puts the pointer over the middle of the box's control <paramref name="id"/> and presses it, leaving
    /// the button down: the frames are pumped around it as a player's clicking pumps them, and the frame of
    /// the press is the one a test reads what the game was told of it on.
    /// </summary>
    internal void PressTheMouseOn(string id)
    {
        var over = this.Box.Tree.RectangleOf(this.Box.Tree.WidgetOf(id));
        this.PressTheMouseAt(over.X + (over.Width / 2), over.Y + (over.Height / 2));
    }

    /// <summary>The same, at one point of the window, for a press the box is nowhere near.</summary>
    internal void PressTheMouseAt(int x, int y)
    {
        _mouseX = x;
        _mouseY = y;
        _host.Injection.MoveMouse(_mouseX, _mouseY, 0, 0);
        this.Frame();
        _host.Injection.PressMouseButton(MouseButton.Left, _mouseX, _mouseY);
        this.Frame();
    }

    /// <summary>Lets the button go where it went down, which is the frame a click lands on.</summary>
    internal void LetTheMouseGo()
    {
        _host.Injection.ReleaseMouseButton(MouseButton.Left, _mouseX, _mouseY);
        this.Frame();
    }

    /// <summary>Pumps <paramref name="frames"/> frames, for whatever a frame carries onward.</summary>
    internal void Frames(int frames)
    {
        for (var more = 0; more < frames; more++)
        {
            this.Frame();
        }
    }

    /// <summary>Presses one key, pumps the frame that answers it, and lets the key go again.</summary>
    internal void Press(Key key)
    {
        _host.Injection.PressKey(key);
        this.Frame();
        _host.Injection.ReleaseKey(key);
        this.Frame();
    }

    /// <summary>
    /// One whole frame with a key the game's own pack bound pressed in it, which is the frame a player
    /// walking around pays for: the report's own walk of the frame's keys runs and asks the bindings what
    /// each one means, and finds nothing of its own.
    /// </summary>
    internal void AFrameWithTheGamesOwnKeyPressed()
    {
        _host.Injection.PressKey(_theGamesOwnKey);

        // Not through Frame(), whose assertion builds a constraint object: a measured frame may allocate
        // nothing, and what is being measured is the engine's own path and not the harness's.
        _host.NextFrame(default);
        _host.Injection.ReleaseKey(_theGamesOwnKey);
    }

    /// <summary>Presses one key and holds it down over <paramref name="frames"/> further frames.</summary>
    internal void PressAndHold(Key key, int frames)
    {
        _host.Injection.PressKey(key);
        this.Frame();
        for (var more = 0; more < frames; more++)
        {
            _host.Injection.RepeatKey(key);
            this.Frame();
        }
    }

    /// <summary>Whether a bound action was pressed over the latest frame, as the host resolved it.</summary>
    internal bool WasPressed(NamespacedId action) => _host.Bindings.Action(action).WasPressed;

    /// <summary>
    /// What the report surface takes of the latest frame's input, asked again without pumping another: the
    /// whole of what an idle report path costs the thread that draws.
    /// </summary>
    internal void WhatTheReportTookThisFrame() =>
        _ = this.Reporting.WhatTheReportTook(
            _input ?? throw new InvalidOperationException("No frame was pumped."));

    /// <summary>
    /// Pumps frames until every piece of a capture has been made - the thread that writes the files and each
    /// slot's download buffer - or fails the test. The preparation takes its warm-up picture on the piece
    /// after the last of those, so the frame after this one is the frame that takes it
    /// (MomentReporting.MakeOnePieceOfWhatAPressNeeds).
    /// </summary>
    internal void FramesUntilEveryPieceOfACaptureIsMade() =>
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    this.Frame();
                    return _host.PiecesOfACaptureMade == _host.PicturesHeldAtOnce + 1;
                },
                HowLongAReportMayTake),
            Is.True,
            "every piece of a capture was made before any picture was taken");

    /// <summary>
    /// Pumps frames until <paramref name="pieces"/> of the preparation have been made, or fails the test:
    /// one is made a frame, so this is how a test presses the key on a frame of its choosing in the middle of
    /// the preparation (<see cref="MomentReporting.OneTimePiecesMade"/>).
    /// </summary>
    internal void FramesUntilThePiecesMadeAre(int pieces) =>
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    this.Frame();
                    return this.Reporting.OneTimePiecesMade >= pieces;
                },
                HowLongAReportMayTake),
            Is.True,
            $"{pieces} pieces of the preparation were made");

    /// <summary>Pumps frames until the request that was collecting has ended, or fails the test.</summary>
    /// <remarks>
    /// A report is collected on a thread of its own, below normal priority and off the cores the owner's game
    /// is on (scripts/agent-job.ps1), so how long it takes is the PC's to decide and not this test's. The
    /// wait is long enough that only a report that never ends reaches it: it is how a hang is told from a
    /// busy PC, and never a budget anything here is measured against.
    /// </remarks>
    internal void FramesUntilTheReportEnds()
    {
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    this.Frame();
                    return this.Reporting.Collecting is null;
                },
                HowLongAReportMayTake),
            Is.True,
            "the report ended");
    }

    public void Dispose()
    {
        // Before anything waits on the simulation's thread: it may be sitting in a copy a test held back,
        // and a run cannot be stopped while the thread that ticks it is parked in a game's own callback.
        _theWorldMayBeCopied.Set();

        // A frame asks for glyphs, the carry between frames gives the atlas page a write, and the frame
        // after it is what submits that write (see Frame). An atlas released with a write still outstanding
        // would free pixels the GPU is about to read, which the renderer refuses, so the glyphs are run out
        // first: frames until the carry asks for nothing more, each one submitting what the last gave.
        FramesUntilTheGlyphsAreAllOnTheGpu();

        // Before the host, whose renderer owns the atlas pages the box's text drew from.
        _drawn?.Dispose();
        this.Requests?.Dispose();
        _host?.Dispose();
        _log?.Dispose();
        _written.Dispose();

        // After the host, which joins the simulation's thread: the handle outlives every thread that waits on it.
        _theWorldMayBeCopied.Dispose();
    }

    // The glyphs of one box of text take a pass or two of the rasterizer, and a PC with little left to give
    // takes more: enough frames that the last of them is always a carry that asked for nothing.
    private void FramesUntilTheGlyphsAreAllOnTheGpu()
    {
        if (_drawn is null)
        {
            return;
        }

        for (var more = 0; more < MostFramesTheGlyphsTake; more++)
        {
            // Not through Frame(), which asserts: a fixture is disposed after its assertions have been made,
            // and one that failed must not be lost behind a second failure from its own teardown.
            _host.NextFrame(default);
            _ = _drawn.SendGlyphsToTheGpu();

            // What the drawer refuses to be given up over, and the only question worth asking here: a carry
            // that rasterized nothing is the usual first frame of a teardown, because the glyphs were
            // rasterized while the test ran and what is left is the page landing.
            if (_drawn.PagesWaitingForTheGpu == 0)
            {
                return;
            }
        }
    }

    /// <summary>What the run has written to its log, which is where the report's diagnostics land.</summary>
    internal string TheLog()
    {
        _log.Flush();
        return System.Text.Encoding.UTF8.GetString(_written.GetBuffer(), 0, (int)_written.Position);
    }

    /// <summary>
    /// Holds the copy of the world back for the rest of the fixture's life, so a request asked for after
    /// this one never gets the evidence it waits for. The simulation's thread sits in the copy it was asked
    /// for until the fixture is taken down, which is a stage that has stopped answering and not a stage that
    /// is merely slow: no number of frames brings the copy in.
    /// </summary>
    internal void HoldTheWorldCopyBack() => _theWorldMayBeCopied.Reset();

    /// <summary>
    /// Lets the copy <see cref="HoldTheWorldCopyBack"/> held through, and answers once the simulation has
    /// taken it: the copy is then sitting in the host for the next frame to read, which is what a test
    /// needs settled before it asks for the report that frame would hand the copy to.
    /// </summary>
    internal void LetTheWorldBeCopied()
    {
        var taken = this.WorldsCopied;
        _theWorldMayBeCopied.Set();
        Assert.That(
            SpinWait.SpinUntil(() => this.WorldsCopied > taken, HowLongAReportMayTake),
            Is.True,
            "the simulation took the copy it was holding back");
    }

    // The game's own copy of its world, taken on the simulation's thread between two ticks. A real game
    // writes a save here; this one writes the tick it was taken at, which is all any test reads back.
    private StateOfTheMoment CopyTheWorld(long tick)
    {
        _theWorldMayBeCopied.Wait();
        _ = Interlocked.Increment(ref _worldsCopied);
        return new StateOfTheMoment(
            tick, to => to.Write(System.Text.Encoding.UTF8.GetBytes($"the world at {tick}")), NotCopied: null);
    }

    private sealed class CountedTicks
    {
        private long _tick;

        internal long Tick => Volatile.Read(ref _tick);

        internal bool Advance()
        {
            Interlocked.Increment(ref _tick);
            return true;
        }
    }
}
