// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Where a screen is read and checked (goal work/m5-layout-files, <c>Performance</c>): reading a pack's
/// layout files, parsing them and checking every widget, binding and reference happens in a content load,
/// which belongs to no frame. A game opening a screen while it draws runs that load on a thread of its own,
/// and the thread drawing frames neither runs any of it nor waits for it.
/// </summary>
public class ScreenLoadThreadTests
{
    private const int PixelSize = 11;

    private const int AreaWidth = 640;

    private const int AreaHeight = 480;

    // Enough widgets that the load is milliseconds of reading, parsing and checking while a frame of the
    // screen on view is microseconds: a frame thread that had to wait for the load would draw none.
    private const int WidgetsOfTheArrivingScreen = 500;

    private const string Showing = "testpack.screens:main";

    private const string Arriving = "testpack.screens:arriving";

    private const string AScreenOnView = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:body",
            "screen": "testpack.screens:main", "kind": "engine:column" },
          { "type": "engine:widget", "id": "testpack.screens:greeting",
            "screen": "testpack.screens:main", "kind": "engine:text",
            "holder": "testpack.screens:body", "text": "Trade" }
        ]
        """;

    [Test]
    public void Load_AScreenReadAndCheckedOnAThreadOfItsOwn_DrewFramesOfTheScreenOnViewWhileItRan()
    {
        using var onView = TestFolder.Create();
        using var arriving = TestFolder.Create();
        var showing = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var shown = ScreenPacks.Written(showing, onView, AScreenOnView);
        Assert.That(shown.Errors, Is.Empty, Faults(shown.Errors));
        var tree = new WidgetTree();
        showing.Open(tree, new NamespacedId(Showing), new FixedAdvanceFontFace(), PixelSize);
        var list = DrawListFor(WidgetsOfTheArrivingScreen);
        var opening = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var loadThread = 0;
        var faults = -1;
        var reading = false;
        var read = false;

        var loader = new ThreadOfItsOwn(() =>
        {
            loadThread = Environment.CurrentManagedThreadId;
            Volatile.Write(ref reading, true);
            var load = ScreenPacks.Written(opening, arriving, APackOf(WidgetsOfTheArrivingScreen));
            faults = load.Errors.Length;
            Volatile.Write(ref read, true);
        });
        var framesWhileReading = 0;
        while (!Volatile.Read(ref read))
        {
            tree.LayOut(AreaWidth, AreaHeight);
            list.StartFrame(tree.RectangleOf(WidgetTree.Root));
            tree.WriteDrawList(list, WidgetLooks.Neutral);
            if (Volatile.Read(ref reading))
            {
                framesWhileReading++;
            }
        }

        loader.Join();

        Assert.Multiple(() =>
        {
            Assert.That(loadThread, Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "the reading and checking ran on a thread of its own");
            Assert.That(framesWhileReading, Is.GreaterThan(0),
                "the thread drawing frames kept drawing them while the screen was read and checked");
            Assert.That(faults, Is.Zero, "the arriving screen was checked, not only parsed");
            Assert.That(opening.Screens.Select(screen => screen.Id.ToString()), Does.Contain(Arriving));
        });

        // The screen the load checked opens on the frame thread, which is the only part of it a frame pays
        // for, and it holds every widget the file declared.
        opening.Open(tree, new NamespacedId(Arriving), new FixedAdvanceFontFace(), PixelSize);
        Assert.That(tree.Count - 1, Is.EqualTo(WidgetsOfTheArrivingScreen));
    }

    // A screen of one column holding a text widget per row, which is the shape the scene opens at 5,000
    // (src/Economicon.Cli/ScreenOpenUnderLoad.cs) at a size a fast test can read.
    private static string APackOf(int widgets)
    {
        var file = new StringBuilder("[\n  { \"type\": \"engine:screen\", \"id\": \"")
            .Append(Arriving)
            .Append("\" },\n  { \"type\": \"engine:widget\", \"id\": \"testpack.screens:body\", ")
            .Append("\"screen\": \"")
            .Append(Arriving)
            .Append("\", \"kind\": \"engine:column\" }");
        for (var widget = 1; widget < widgets; widget++)
        {
            file.Append(",\n  { \"type\": \"engine:widget\", \"id\": \"testpack.screens:row-")
                .Append(widget.ToString(CultureInfo.InvariantCulture))
                .Append("\", \"screen\": \"")
                .Append(Arriving)
                .Append("\", \"kind\": \"engine:text\", \"holder\": \"testpack.screens:body\", ")
                .Append("\"text\": \"row\" }");
        }

        return file.Append("\n]\n").ToString();
    }

    // Room for a background and a text run per widget, and five glyphs of text in each.
    private static UiDrawList DrawListFor(int widgets) =>
        new(new DrawQuad[widgets + 1], new DrawGlyphRun[widgets], new LaidOutGlyph[widgets * 5]);

    private static string Faults(IEnumerable<Content.ContentError> errors) =>
        string.Join("; ", errors.Select(fault => fault.Message));
}
