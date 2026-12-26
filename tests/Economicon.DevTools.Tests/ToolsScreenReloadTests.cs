// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools' own screen built again out of a layout read again, which is the path every screen of a game in
/// mod-development mode goes down: their pack is pack content like any other, so an edit to one of their
/// layout files reaches them the way an edit to a game's own screen reaches that
/// (work/m5-mod-dev-mode/goal.md, T3). What was typed into the console survives it.
/// </summary>
// One process holds one SDL app, and the host these tools open over starts one.
[NonParallelizable]
public class ToolsScreenReloadTests
{
    private const string TheConsoleHeading = "economicon.devtools:console-heading";
    private const string TheConsoleEntry = "economicon.devtools:console-entry";
    private const string TheModsWording = "Console, restyled by a mod";
    private const string TheToolsOwnWording = "Console";
    private const string Typed = "world:tick";

    [Test]
    public void PutOnViewWhatWasBuiltAgain_AfterTheToolsLayoutWasReadAgain_ShowsTheEditedWidgetAndKeepsTheTypedLine()
    {
        using var opened = Tools();
        var screen = opened.Screen;
        screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
        screen.Tree.LayOut(ToolsOverTheControlApi.PanelWidth, ToolsOverTheControlApi.PanelHeight);
        TypeIntoTheConsole(screen);
        var before = screen.Tree;

        Assert.That(opened.Tools.ReadAgain(TestPackFolder.RestyleMod).Errors, Is.Empty, "the layout read again");
        Assert.That(screen.BuildItAgain(LoadedTools.Face, LoadedTools.PixelSize), Is.True, "the build started");
        opened.WaitForTheBuild();
        Assert.That(screen.PutOnViewWhatWasBuiltAgain(), Is.True, "and one frame put it on view");

        Assert.Multiple(() =>
        {
            Assert.That(TextOf(screen, TheConsoleHeading), Is.EqualTo(TheModsWording));
            Assert.That(screen.Tree, Is.Not.SameAs(before), "a tree built again is on view");
            Assert.That(before.Screen, Is.EqualTo(ToolsScreen.Screen), "and the one before it was left as it was");
            Assert.That(
                screen.Tree.StateOf<TextFieldWidget>(screen.Tree.WidgetOf(TheConsoleEntry)).Editable.Text.ToString(),
                Is.EqualTo(Typed),
                "with the line that was being typed still in the console");
            Assert.That(
                screen.Tree.IdOf(screen.Tree.Focused),
                Is.EqualTo(TheConsoleEntry),
                "and the keyboard still in it");
        });
    }

    [Test]
    public void PutOnViewWhatWasBuiltAgain_WithNothingBuilt_PutsNothingOnViewAndLeavesTheToolsAsTheyWere()
    {
        using var opened = Tools();
        opened.Screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
        var before = opened.Screen.Tree;

        Assert.Multiple(() =>
        {
            Assert.That(opened.Screen.PutOnViewWhatWasBuiltAgain(), Is.False);
            Assert.That(opened.Screen.Tree, Is.SameAs(before));
            Assert.That(TextOf(opened.Screen, TheConsoleHeading), Is.EqualTo(TheToolsOwnWording));
        });
    }

    [Test]
    public void BuildItAgain_WithTheToolsClosed_StartsNothing()
    {
        using var opened = Tools();

        Assert.That(opened.Screen.BuildItAgain(LoadedTools.Face, LoadedTools.PixelSize), Is.False);
    }

    private static void TypeIntoTheConsole(ToolsScreen screen)
    {
        var entry = screen.Tree.WidgetOf(TheConsoleEntry);
        screen.Tree.Focus(entry);
        screen.Tree.StateOf<TextFieldWidget>(entry).Editable.Insert(Typed);
    }

    private static string TextOf(ToolsScreen screen, string widget) =>
        screen.Tree.TextOf(screen.Tree.WidgetOf(widget)).ToString();

    // The tools over a host whose clock stands still, with the libraries their pack was read into, so a test
    // can read that pack again into the same libraries.
    private static OpenToolsAndTheirPack Tools()
    {
        var tools = LoadedTools.Read();
        Assert.That(tools.Load.Errors, Is.Empty, tools.Faults());
        var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        try
        {
            var host = HostOfCountedTicks.Started(log, new HeldClock());
            try
            {
                return new OpenToolsAndTheirPack(log, host, tools);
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

    // The tools over a host of their own, with the libraries their pack was read into and the one thread a
    // build of the screen again runs on, which a test waits for rather than sleeping until it is done.
    private sealed class OpenToolsAndTheirPack : IDisposable
    {
        private readonly JsonLinesLog _log;
        private readonly GameHost _host;
        private Thread? _background;

        internal OpenToolsAndTheirPack(JsonLinesLog log, GameHost host, LoadedTools tools)
        {
            _log = log;
            _host = host;
            this.Tools = tools;
            this.Screen = new ToolsScreen(
                tools.Screens,
                tools.Themes,
                new TimeControls(host),
                new ConsoleOfKnownLines().Run,
                new ListedTunables().Change,
                new StateQueries(host),
                work =>
                {
                    _background = new Thread(() => work()) { IsBackground = true };
                    _background.Start();
                });
        }

        internal ToolsScreen Screen { get; }

        internal LoadedTools Tools { get; }

        internal void WaitForTheBuild()
        {
            _background!.Join();
            _background = null;
        }

        public void Dispose()
        {
            _background?.Join();
            _host.Dispose();
            _log.Dispose();
        }
    }
}
