// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What a click on one of the tools' buttons does: the command its layout file named, run against whatever
/// was typed into the field beside it, with the answer showing in the tool's own widget. The host behind
/// these runs on a clock that stands still, so every tick the time controls report is one a control asked
/// for.
/// </summary>
[NonParallelizable]
public class ToolsCommandTests
{
    private const string Transcript = "economicon.devtools:console-transcript";

    private const string Answer = "economicon.devtools:tunables-answer";

    private const string State = "economicon.devtools:time-state";

    [Test]
    public void Run_ALineTypedIntoTheConsolesEntry_ShowsTheLineAndWhatItWasAnsweredWith()
    {
        using var tools = Open();
        tools.Type("economicon.devtools:console-entry", ConsoleOfKnownLines.TheLineItRuns);

        tools.Click("economicon.devtools:console-run");

        Assert.That(
            tools.Shown(Transcript),
            Is.EqualTo("> " + ConsoleOfKnownLines.TheLineItRuns + "\n" + ConsoleOfKnownLines.TheAnswerItGives));
    }

    [Test]
    public void Run_WithNothingTypedIntoTheEntry_RunsNothingAndShowsNothing()
    {
        using var tools = Open();

        tools.Click("economicon.devtools:console-run");

        Assert.That(tools.Shown(Transcript), Is.Empty);
    }

    [Test]
    public void ListTheTunables_WhatTheHostRead_ShowsEveryLineOfItInThePanelsOwnWidget()
    {
        using var tools = Open();

        tools.Screen.ListTheTunables("sample:growth  fixed point  0.5 to 2  1.0\nsample:crowd  whole  0 to 99  7");
        tools.Screen.Refresh(-1);

        Assert.That(
            tools.Shown("economicon.devtools:tunables-listing"),
            Is.EqualTo("sample:growth  fixed point  0.5 to 2  1.0\nsample:crowd  whole  0 to 99  7"));
    }

    [Test]
    public void Set_ATunableNamedAndAValueTyped_ShowsWhatTheChangeWasAnsweredWith()
    {
        using var tools = Open();
        tools.Type("economicon.devtools:tunable-name", ListedTunables.Tunable);
        tools.Type("economicon.devtools:tunable-value", "1");

        tools.Click("economicon.devtools:tunable-set");

        Assert.That(tools.Shown(Answer), Is.EqualTo(ListedTunables.TakenAtTheNextTick));
    }

    [Test]
    public void Set_WithNoTunableNamed_SubmitsNothingAndSaysToNameOne()
    {
        using var tools = Open();
        tools.Type("economicon.devtools:tunable-value", "1");

        tools.Click("economicon.devtools:tunable-set");

        Assert.That(tools.Shown(Answer), Is.EqualTo("Name the tunable to change."));
    }

    [Test]
    public void Hold_ThenStep_ShowsTheRunHeldAndThenOneTickFurtherOn()
    {
        using var tools = Open();

        tools.Click("economicon.devtools:pause");
        var held = tools.Shown(State);
        tools.Click("economicon.devtools:step");

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.EqualTo("Tick 0, held at speed 3 (20 ticks a second)"));
            Assert.That(tools.Shown(State), Is.EqualTo("Tick 1, held at speed 3 (20 ticks a second)"));
        });
    }

    [Test]
    public void Step_WhileTheRunGoesOn_RunsNoTickAndSaysToHoldItFirst()
    {
        using var tools = Open();

        tools.Click("economicon.devtools:step");

        Assert.Multiple(() =>
        {
            Assert.That(tools.Shown(State), Is.EqualTo("Hold the run before stepping it one tick."));
            Assert.That(tools.Host.Tick, Is.Zero);
        });
    }

    [TestCase("economicon.devtools:speed-1", "Tick 0, held at speed 1 (5 ticks a second)")]
    [TestCase("economicon.devtools:speed-5", "Tick 0, held at speed 5 (80 ticks a second)")]
    public void ASpeed_ClickedWhileTheRunIsHeld_ShowsTheRunAtThatSpeedAndStillHeld(string button, string shown)
    {
        using var tools = Open();
        tools.Click("economicon.devtools:pause");

        tools.Click(button);

        Assert.That(tools.Shown(State), Is.EqualTo(shown));
    }

    [Test]
    public void GoOn_AfterTheRunWasHeld_ShowsItRunningAgain()
    {
        using var tools = Open();
        tools.Click("economicon.devtools:pause");

        tools.Click("economicon.devtools:resume");

        Assert.That(tools.Shown(State), Is.EqualTo("Tick 0, running at speed 3 (20 ticks a second)"));
    }

    // The tools open over a host whose clock stands still, laid out at the size their own panel asks for so
    // a click by widget ID lands on the button it names. The console and the tunable change are answered by
    // the two stand-ins a game's program hands in.
    private static DrivenTools Open()
    {
        var loaded = LoadedTools.Read();
        Assert.That(loaded.Load.Errors, Is.Empty, loaded.Faults());
        var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        try
        {
            var host = HostOfCountedTicks.Started(log, new HeldClock());
            try
            {
                var console = new ConsoleOfKnownLines();
                var tunables = new ListedTunables();
                var time = new TimeControls(host);
                var screen = new ToolsScreen(
                    loaded.Screens, loaded.Themes, time, console.Run, tunables.Change,
                    new StateQueries(host));
                screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
                screen.Tree.LayOut(ToolsOverTheControlApi.PanelWidth, ToolsOverTheControlApi.PanelHeight);
                return new DrivenTools(log, host, screen, time);
            }
            catch
            {
                host.Dispose();
                throw;
            }
        }
        catch
        {
            log.Dispose();
            throw;
        }
    }

    /// <summary>The tools open over a started host, driven by widget ID as an agent drives them.</summary>
    private sealed record DrivenTools(
        JsonLinesLog Log, Economicon.Host.GameHost Host, ToolsScreen Screen, TimeControls Time) : IDisposable
    {
        private long _milliseconds;

        /// <summary>Types into one of the tools' fields, which must take the keyboard.</summary>
        internal void Type(string id, string text) =>
            Assert.That(this.Screen.Tree.TypeInto(id, text), Is.EqualTo(InputRefusal.None), id);

        /// <summary>
        /// Clicks one of the tools' buttons and gives the command it was bound to, then writes what moved
        /// into the widgets, which is the pair of steps a frame takes.
        /// </summary>
        internal void Click(string id)
        {
            Assert.That(
                this.Screen.ClickAndGiveWhatIsBound(id, ++_milliseconds), Is.EqualTo(InputRefusal.None), id);
            this.Screen.Refresh(-1);

            // A time control is queued and answered on a later frame, so the frames that wait for it are
            // drawn here, exactly as a game's own loop draws them (TimeControls).
            Assert.That(
                SpinWait.SpinUntil(
                    () =>
                    {
                        this.Screen.Refresh(-1);
                        return !this.Time.Waiting;
                    },
                    60_000),
                Is.True,
                $"the run answered what the click on {id} asked it");
            this.Screen.Tree.LayOut(ToolsOverTheControlApi.PanelWidth, ToolsOverTheControlApi.PanelHeight);
        }

        /// <summary>What one of the tools' widgets says, read out of the tree as an agent reads it.</summary>
        internal string Shown(string id) =>
            this.Screen.Tree.StateOf<TextWidget>(this.Screen.Tree.WidgetOf(id)).Text;

        public void Dispose()
        {
            this.Host.Dispose();
            this.Log.Dispose();
        }
    }
}
