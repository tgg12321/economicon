// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools on the key their own pack binds them to: a press of it opens them over whatever the game is
/// drawing and the next press closes them again, the keys they take while they are open reach no action the
/// game bound, and a mod that patches the binding moves them onto another key without a line of code changing
/// (work/m5-devtools-console/goal.md, <i>Done when</i>).
/// </summary>
/// <remarks>
/// Not run beside another fixture: these tests open a game host, and one process holds one SDL app at a time.
/// </remarks>
[NonParallelizable]
public class DevelopmentToolsTests
{
    /// <summary>What the tools' own pack binds opening them to, which no file of the engine names.</summary>
    private const string TheBindingThePackDeclares = "economicon.devtools:open-the-tools-on-f1";

    /// <summary>The key the mod beside the tools' pack patches that binding onto.</summary>
    private const Key TheKeyTheModMovesThemTo = Key.F4;

    /// <summary>An action a game's own pack binds to a key, which the tools must not swallow when closed.</summary>
    private static readonly NamespacedId Walking = new("testpack.bindings:walk");

    private static readonly Key WalkingKey = Key.W;

    [Test]
    public void Read_TheEnginesOwnToolsPack_BindsOpeningTheToolsToOneKey()
    {
        var tools = LoadedTools.Read();

        Assert.Multiple(() =>
        {
            Assert.That(tools.Load.Errors, Is.Empty, tools.Faults());
            Assert.That(
                tools.Bindings.TryKey(DevelopmentTools.OpenAction, out var key),
                Is.True,
                "the key the tools open on is a binding def of their own pack");
            Assert.That(key, Is.Not.EqualTo(Key.Unknown));
        });
    }

    [Test]
    public void WhatTheToolsTook_TheOpenKeyPressed_OpensTheToolsAndLeavesTheRunningScreenAsItWas()
    {
        using var game = new GameUnderTheTools();

        game.Press(game.TheOpenKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.ToolsAreOpen, Is.True);
            Assert.That(game.TheRunningScreenStillShowsItsOwnWidget, Is.True);
        });
    }

    [Test]
    public void WhatTheToolsTook_TheOpenKeyPressedTwice_ClosesTheToolsAgain()
    {
        using var game = new GameUnderTheTools();

        game.Press(game.TheOpenKey);
        game.Press(game.TheOpenKey);

        Assert.That(game.ToolsAreOpen, Is.False);
    }

    [Test]
    public void WhatTheToolsTook_WhileTheToolsAreOpen_KeepsThatKeyFromTheActionTheGameBoundItTo()
    {
        using var game = new GameUnderTheTools();
        game.Press(game.TheOpenKey);

        game.Press(WalkingKey);

        Assert.That(game.WasPressed(Walking), Is.False, "the tools hold the keyboard while they are open");
    }

    [Test]
    public void WhatTheToolsTook_OnceTheToolsAreClosedAgain_LetsThatKeyReachTheGamesOwnAction()
    {
        using var game = new GameUnderTheTools();
        game.Press(game.TheOpenKey);
        game.Press(game.TheOpenKey);

        game.Press(WalkingKey);

        Assert.That(game.WasPressed(Walking), Is.True);
    }

    [Test]
    public void WhatTheToolsTook_ThePressThatClosesTheTools_IsTakenAndNothingElseIs()
    {
        using var game = new GameUnderTheTools();
        game.Press(game.TheOpenKey);

        game.Press(game.TheOpenKey);

        Assert.Multiple(() =>
        {
            Assert.That(
                game.TookLastFrame(game.TheOpenKey),
                Is.True,
                "the press that closed the tools was theirs, so no action the game bound to it fires");
            Assert.That(
                game.TookLastFrame(WalkingKey),
                Is.False,
                "and with the tools closed again the rest of the keyboard is the game's");
        });
    }

    [Test]
    public void Read_AModThatPatchesTheOpenBinding_MovesTheToolsOntoTheKeyItNames()
    {
        var tools = LoadedTools.Read(TestPackFolder.RebindingMod);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Load.Errors, Is.Empty, tools.Faults());
            Assert.That(tools.Bindings.TryKey(DevelopmentTools.OpenAction, out var key), Is.True);
            Assert.That(key, Is.EqualTo(TheKeyTheModMovesThemTo));
        });
    }

    [Test]
    public void WhatTheToolsTook_WithAModPatchingTheBinding_OpensTheToolsOnTheKeyTheModNames()
    {
        using var game = new GameUnderTheTools(TestPackFolder.RebindingMod);

        game.Press(TheKeyTheModMovesThemTo);

        Assert.Multiple(() =>
        {
            Assert.That(game.TheOpenKey, Is.EqualTo(TheKeyTheModMovesThemTo));
            Assert.That(game.ToolsAreOpen, Is.True);
        });
    }

    /// <summary>
    /// The one binding of the pack, named here so that a pack renaming it is caught: a mod patches a binding
    /// by its ID, so the ID is as much the tools' promise to a modder as the widget IDs are.
    /// </summary>
    [Test]
    public void Read_TheEnginesOwnToolsPack_DeclaresTheOpenBindingUnderTheIdAModWouldPatch()
    {
        var tools = LoadedTools.Read();

        Assert.That(
            tools.Load.Defs.Select(def => def.Id.ToString()),
            Has.Member(TheBindingThePackDeclares));
    }

    /// <summary>
    /// A game with the tools over it, composed the way a game's program composes them: a host whose own
    /// bindings the tools' pack and the game's pack were loaded into, a screen of the game's own that keeps
    /// drawing underneath, and the tools handed to the host as its interface step.
    /// </summary>
    private sealed class GameUnderTheTools : IDisposable
    {
        /// <summary>The widget the game's own screen shows, which opening the tools must leave alone.</summary>
        private const string TheGamesOwnWidget = "sample:label";

        private readonly JsonLinesLog _log;
        private readonly GameHost _host;
        private readonly WidgetTree _running = new();
        private readonly ToolsScreen _screen;
        private KeySet? _tookLastFrame;

        /// <summary>A started game with the tools closed over it and one frame of nothing already pumped.</summary>
        /// <param name="mods">Pack folders loaded after the tools' own, such as one that rebinds their key.</param>
        public GameUnderTheTools(params string[] mods)
        {
            _log = new JsonLinesLog(Stream.Null, 0, Microsoft.Extensions.Logging.LogLevel.Information);
            try
            {
                _host = HostOfCountedTicks.Started(_log, new HeldClock());
            }
            catch
            {
                _log.Dispose();
                throw;
            }

            try
            {
                var loaded = LoadedTools.Into(_host.Bindings, [TestPackFolder.GameBindings, .. mods]);
                Assert.That(loaded.Load.Errors, Is.Empty, loaded.Faults());
                _screen = new ToolsScreen(
                    loaded.Screens,
                    loaded.Themes,
                    new TimeControls(_host),
                    line => "ran " + line,
                    (tunable, value) => $"{tunable} is now {value}");
                var tools = new DevelopmentTools(
                    _screen, _host.Bindings, LoadedTools.Face, LoadedTools.PixelSize);
                _host.InputStep = input =>
                {
                    var took = tools.WhatTheToolsTook(input);
                    _tookLastFrame = took.KeysTaken;
                    return took;
                };
                TheGamesOwnScreen();

                // One frame of nothing, so no press a construction injected is still waiting to be pumped.
                _host.Injection.MoveMouse(0, 0, 0, 0);
                Frame();
            }
            catch
            {
                this.Dispose();
                throw;
            }
        }

        /// <summary>The key the loaded packs bound opening the tools to, which no test names itself.</summary>
        public Key TheOpenKey =>
            _host.Bindings.TryKey(DevelopmentTools.OpenAction, out var key) ? key : Key.Unknown;

        public bool ToolsAreOpen => _screen.IsOpen;

        /// <summary>Whether the game's own screen still shows the widget it was built with.</summary>
        public bool TheRunningScreenStillShowsItsOwnWidget =>
            _running.WidgetOf(TheGamesOwnWidget) != WidgetTree.NoWidget
            && _running.IsShown(_running.WidgetOf(TheGamesOwnWidget));

        /// <summary>Presses one key, pumps the frame that answers it, and lets the key go again.</summary>
        public void Press(Key key)
        {
            _host.Injection.PressKey(key);
            Frame();
            _host.Injection.ReleaseKey(key);
        }

        /// <summary>Whether a bound action was pressed over the latest frame, as the host resolved it.</summary>
        public bool WasPressed(NamespacedId action) => _host.Bindings.Action(action).WasPressed;

        /// <summary>Whether the tools took that key over the latest frame.</summary>
        public bool TookLastFrame(Key key) => _tookLastFrame?.Contains(key) ?? false;

        public void Dispose()
        {
            _host?.Dispose();
            _log.Dispose();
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
            _host.NextFrame(default);
            Assert.That(_host.Report.HostFrame, Is.GreaterThan(before), "the frame pumped");
        }
    }
}
