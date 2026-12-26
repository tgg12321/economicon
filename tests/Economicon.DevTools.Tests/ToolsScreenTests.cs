// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools as the engine's own pack writes them: every widget of the console, the tunables panel and the
/// time controls comes out of a layout file of <c>economicon.devtools</c> under the ID that file gave it,
/// their look comes out of the theme file beside those, and they open over a running screen and close again
/// without the screen underneath noticing (work/m5-devtools-console/goal.md, <i>Done when</i>).
/// </summary>
public class ToolsScreenTests
{
    /// <summary>
    /// Every widget the three layout files declare. A pack that stopped declaring one of them, or declared it
    /// under another ID, would leave the tools short of a control an agent drives them by.
    /// </summary>
    private static readonly string[] TheWidgetsTheToolsPackDeclares =
    [
        "economicon.devtools:panel",
        "economicon.devtools:time",
        "economicon.devtools:tools-below-the-time",
        "economicon.devtools:console-and-tunables",
        "economicon.devtools:time-state",
        "economicon.devtools:pause",
        "economicon.devtools:resume",
        "economicon.devtools:step",
        "economicon.devtools:speed-1",
        "economicon.devtools:speed-2",
        "economicon.devtools:speed-3",
        "economicon.devtools:speed-4",
        "economicon.devtools:speed-5",
        "economicon.devtools:tunables",
        "economicon.devtools:tunables-heading",
        "economicon.devtools:tunables-listing",
        "economicon.devtools:tunables-entry",
        "economicon.devtools:tunable-name",
        "economicon.devtools:tunable-value",
        "economicon.devtools:tunable-set",
        "economicon.devtools:tunables-answer",
        "economicon.devtools:console",
        "economicon.devtools:console-heading",
        "economicon.devtools:console-transcript",
        "economicon.devtools:console-line",
        "economicon.devtools:console-entry",
        "economicon.devtools:console-run",
        "economicon.devtools:inspector",
        "economicon.devtools:inspector-heading",
        "economicon.devtools:inspector-state",
        "economicon.devtools:inspector-entry",
        "economicon.devtools:inspector-query",
        "economicon.devtools:inspector-open",
        "economicon.devtools:inspector-buttons",
        "economicon.devtools:inspector-what-it-holds",
        "economicon.devtools:inspector-back",
        "economicon.devtools:inspector-forward",
        "economicon.devtools:inspector-page",
        "economicon.devtools:inspector-stores",
        "economicon.devtools:inspector-rows",
        "economicon.devtools:inspector-entity",
        "economicon.devtools:inspector-def",
    ];

    /// <summary>What the tools' own theme draws a heading in, which its theme file sets and nothing else does.</summary>
    private static readonly Rgba HeadingInk = new(0x9f, 0xd0, 0xf2, 0xff);

    [Test]
    public void Read_TheEnginesOwnToolsPack_LoadsWithNoFault()
    {
        var tools = LoadedTools.Read();

        Assert.Multiple(() =>
        {
            Assert.That(tools.Load.Errors, Is.Empty, tools.Faults());
            Assert.That(
                tools.Screens.Screens.Select(screen => screen.Id.ToString()),
                Is.EqualTo(new[] { ToolsScreen.Screen.ToString() }),
                "the three tools are one screen, so they open and close as one view");
        });
    }

    [Test]
    public void Open_TheToolsPack_BuildsEveryWidgetUnderTheIdItsLayoutDefGaveIt()
    {
        using var opened = Tools();

        opened.Screen.Open(LoadedTools.Face, LoadedTools.PixelSize);

        var tree = opened.Screen.Tree;
        Assert.Multiple(() =>
        {
            Assert.That(tree.Screen, Is.EqualTo(ToolsScreen.Screen));
            Assert.That(
                TheWidgetsTheToolsPackDeclares.Select(id => tree.WidgetOf(id)),
                Has.None.EqualTo(WidgetTree.NoWidget),
                "a widget the pack declares is in the tree under the ID the pack gave it");
            Assert.That(
                TheWidgetsTheToolsPackDeclares.Select(id => tree.IdOf(tree.WidgetOf(id))),
                Is.EqualTo(TheWidgetsTheToolsPackDeclares),
                "and reads its own ID back, which is what an agent drives it by");
        });
    }

    [Test]
    public void Open_TheToolsPack_StylesTheirWidgetsFromTheThemeTheirOwnPackCarries()
    {
        using var opened = Tools();
        opened.Screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
        var tree = opened.Screen.Tree;

        var heading = tree.WidgetOf("economicon.devtools:console-heading");
        var transcript = tree.WidgetOf("economicon.devtools:console-transcript");

        Assert.Multiple(() =>
        {
            Assert.That(tree.StyleClassOf(heading), Is.EqualTo("heading"), "the class the layout file wrote");
            Assert.That(
                tree.StyleOf(heading).Foreground,
                Is.EqualTo(HeadingInk),
                "drawn in what the tools' own theme file gives that class");
            Assert.That(
                tree.StyleOf(transcript).Foreground,
                Is.Not.EqualTo(HeadingInk),
                "and a widget of no class takes the plain style of its kind");
        });
    }

    [Test]
    public void Open_OverARunningScreen_DrawsOverItAndLeavesItDrawingWhatItWas()
    {
        using var opened = Tools();
        var running = ARunningScreen();
        var list = new UiDrawList(new DrawQuad[4096], new DrawGlyphRun[4096], new LaidOutGlyph[65536]);
        var alone = QuadsOf(list, running, null);

        opened.Screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
        var withTheTools = QuadsOf(list, running, opened.Screen.Tree);

        Assert.Multiple(() =>
        {
            Assert.That(opened.Screen.IsOpen, Is.True);
            Assert.That(running.Screen, Is.Null, "the screen underneath was never opened in the tools' tree");
            Assert.That(
                withTheTools[..alone.Length],
                Is.EqualTo(alone),
                "the running screen is written into the frame exactly as it was, and first");
            Assert.That(
                withTheTools, Has.Length.GreaterThan(alone.Length), "with the tools' own quads over it");
        });
    }

    [Test]
    public void Close_TheTools_LeavesTheRunningScreenDrawingAsItWas()
    {
        using var opened = Tools();
        var running = ARunningScreen();
        var list = new UiDrawList(new DrawQuad[4096], new DrawGlyphRun[4096], new LaidOutGlyph[65536]);
        var alone = QuadsOf(list, running, null);
        opened.Screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
        QuadsOf(list, running, opened.Screen.Tree);

        opened.Screen.Close();

        Assert.Multiple(() =>
        {
            Assert.That(opened.Screen.IsOpen, Is.False);
            Assert.That(opened.Screen.Tree.ChildCountOf(WidgetTree.Root), Is.Zero);
            Assert.That(
                QuadsOf(list, running, opened.Screen.Tree),
                Is.EqualTo(alone),
                "and the frame holds the running screen's quads and nothing else");
        });
    }

    [Test]
    public void Open_AfterTheToolsWereClosed_BuildsTheScreenFromThePackAgain()
    {
        using var opened = Tools();
        opened.Screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
        opened.Screen.Close();

        opened.Screen.Open(LoadedTools.Face, LoadedTools.PixelSize);

        Assert.That(
            opened.Screen.Tree.WidgetOf("economicon.devtools:console-run"),
            Is.Not.EqualTo(WidgetTree.NoWidget),
            "a second opening binds the new widgets, not the ones the first opening left behind");
    }

    // The tools over a host whose clock stands still, so every tick the time controls report is one a control
    // asked for. The console and the tunable change are answered by the two stand-ins a game's program hands
    // in; no test here reads what either answered.
    private static OpenedTools Tools()
    {
        var tools = LoadedTools.Read();
        Assert.That(tools.Load.Errors, Is.Empty, tools.Faults());
        var log = new JsonLinesLog(Stream.Null, 0, Microsoft.Extensions.Logging.LogLevel.Information);
        try
        {
            var host = HostOfCountedTicks.Started(log, new HeldClock());
            try
            {
                var screen = new ToolsScreen(
                    tools.Screens,
                    tools.Themes,
                    new TimeControls(host),
                    new ConsoleOfKnownLines().Run,
                    new ListedTunables().Change,
                    new StateQueries(host));
                return new OpenedTools(log, host, screen);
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

    // A screen of the game's own, built in code as any screen outside the tools' pack is, laid out so that it
    // writes quads of its own into a frame.
    private static WidgetTree ARunningScreen()
    {
        var tree = new WidgetTree();
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Width = 200, Height = 24 },
            new TextWidget("The game", LoadedTools.Face, LoadedTools.PixelSize),
            styleClass: null,
            "game:heading");
        tree.LayOut(400, 300);
        return tree;
    }

    // One frame of a host that draws the running screen and, when the tools are open, their tree over it.
    private static DrawQuad[] QuadsOf(UiDrawList list, WidgetTree running, WidgetTree? tools)
    {
        list.StartFrame(new LaidOutRect(0, 0, 400, 300));
        running.WriteDrawList(list);
        if (tools?.Screen is not null)
        {
            tools.LayOut(400, 300);
            tools.WriteDrawList(list);
        }

        return [.. list.Quads];
    }

    /// <summary>The tools over a started host, with the log and the host they hold given up together.</summary>
    private sealed record OpenedTools(JsonLinesLog Log, Economicon.Host.GameHost Host, ToolsScreen Screen)
        : IDisposable
    {
        public void Dispose()
        {
            this.Host.Dispose();
            this.Log.Dispose();
        }
    }
}
