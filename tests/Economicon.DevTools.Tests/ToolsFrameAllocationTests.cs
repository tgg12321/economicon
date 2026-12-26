// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Testing;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What the tools cost the frame, in bytes. A game holds 144 frames a second while the simulation works, and
/// a garbage collection is a hitch however small the garbage was, so the tools must touch the heap not at all:
/// not on a frame that only asks whether their key was pressed, and not on a frame that lays them out, works
/// their keyboard and pointer, runs a console line and writes their draw list (work/m5-devtools-console/goal.md, <i>Performance</i>).
/// </summary>
/// <remarks>
/// <see cref="Allocation.Measure"/> counts one thread, which here is the frame's, so nothing may run beside
/// this fixture.
/// </remarks>
[NonParallelizable]
public class ToolsFrameAllocationTests
{
    private const int WarmUpFrames = 40;
    private const int MeasuredFrames = 200;

    [Test]
    public void AFrameOfTheTools_WithThemClosed_AllocatesNothing()
    {
        using var game = new FramesOfTheTools();
        game.PressTheGamesOwnKey();

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => game.AFrameWithThemClosed());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(game.Screen.IsOpen, Is.False, "the tools stayed closed over every frame");
        });
    }

    [Test]
    public void AFrameOfTheTools_WithThemOpenAndOneConsoleLineRunPerFrame_AllocatesNothing()
    {
        using var game = new FramesOfTheTools();
        game.OpenThemAndTypeALine();

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => game.AFrameThatRunsTheLine());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                game.Console.LinesRun,
                Is.EqualTo(WarmUpFrames + MeasuredFrames),
                "one console line ran on every one of those frames");
        });
    }

    [Test]
    public void AFrameOfTheTools_ShowingTheMistakeTheyWereAlreadyShowing_AllocatesNothing()
    {
        using var game = new FramesOfTheTools();
        game.OpenThemAndTypeALine();
        var fault = new ContentError(
            ContentErrorKind.FieldOutOfRange,
            ContentStage.Binding,
            new ContentLocation("economicon.devtools", "defs/theme.json", 12, 34),
            "'#not-a-colour' is no colour");
        Assert.That(game.Screen.ShowWhatAReloadReported(fault), Is.True, "the mistake is on show");

        var allocated = Allocation.Measure(
            WarmUpFrames, MeasuredFrames, _ => game.AFrameShowingTheSameMistake(fault));

        Assert.That(allocated, Is.Zero);
    }

    /// <summary>
    /// The tools over a started host, with the two frames these tests measure: the frame of a game whose
    /// tools are closed, which is the one question it asks them, and the frame of a game whose tools are
    /// open, which lays them out, runs the line standing in the console's entry and writes their draw list.
    /// </summary>
    private sealed class FramesOfTheTools : IDisposable
    {
        private const string Entry = "economicon.devtools:console-entry";
        private const string Run = "economicon.devtools:console-run";

        private readonly GameUnderTheTools _game = new();
        private readonly UiDrawList _list = new(new DrawQuad[8192], new DrawGlyphRun[8192], new LaidOutGlyph[262144]);
        private long _milliseconds;

        internal ToolsScreen Screen => _game.Screen;

        internal ConsoleOfKnownLines Console => _game.Console;

        /// <summary>
        /// Presses a key the game's own pack bound, so the frames measured afterwards are asked about input
        /// a game really carries rather than about an empty one.
        /// </summary>
        internal void PressTheGamesOwnKey() => _game.Press(_game.TheGamesOwnKey);

        /// <summary>Opens the tools and leaves a line standing in the console's entry, ready to be run.</summary>
        internal void OpenThemAndTypeALine()
        {
            _game.Press(_game.TheOpenKey);

            // A frame with nothing pressed, so no press of the open key is left standing in the input the
            // measured frames ask the tools about: that press would close them again.
            _game.AQuietFrame();
            Assert.That(this.Screen.IsOpen, Is.True);
            Assert.That(
                this.Screen.Tree.TypeInto(Entry, ConsoleOfKnownLines.TheLineItRuns),
                Is.EqualTo(InputRefusal.None));
        }

        /// <summary>What a game whose tools are closed asks them every frame, and nothing more.</summary>
        internal void AFrameWithThemClosed() => _game.WhatTheToolsTookThisFrame();

        /// <summary>
        /// A frame of a game whose tools are open: the tools' own frame step, which lays them out and works
        /// their keyboard and pointer, the line in the console's entry run, what moved written into the
        /// widgets, and the draw list the renderer is handed.
        /// </summary>
        internal void AFrameThatRunsTheLine()
        {
            _game.WhatTheToolsTookThisFrame();
            _ = this.Screen.ClickAndGiveWhatIsBound(Run, ++_milliseconds);
            _ = this.Screen.Refresh(_game.Tick);
            _list.StartFrame(new LaidOutRect(0, 0, ToolsOverTheControlApi.PanelWidth, ToolsOverTheControlApi.PanelHeight));
            this.Screen.Tree.WriteDrawList(_list);
        }

        /// <summary>
        /// A frame of a game whose last reload was refused: it is told the same mistake again, as a game
        /// tells its tools whatever the reload reports, and writes what moved into the widgets.
        /// </summary>
        internal void AFrameShowingTheSameMistake(ContentError fault)
        {
            _game.WhatTheToolsTookThisFrame();
            _ = this.Screen.ShowWhatAReloadReported(fault);
            _ = this.Screen.Refresh(_game.Tick);
        }

        public void Dispose() => _game.Dispose();
    }
}
