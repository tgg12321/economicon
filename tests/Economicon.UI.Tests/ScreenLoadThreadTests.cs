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

    private const int WidgetsOfTheArrivingScreen = 500;

    // How long the check of the arriving screen stays open for a frame. Only a frame thread that has to wait
    // for the load reaches it, and the test then fails rather than hanging.
    private static readonly TimeSpan LongestWaitForAFrame = TimeSpan.FromSeconds(30);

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
        using var held = new HeldOpenType();
        var kinds = new WidgetTypes();
        kinds.Register(new NamespacedId("testmod:ui"), held);
        var showing = new ScreenLibrary(kinds, new ViewModelTypes());
        var shown = ScreenPacks.Written(showing, onView, AScreenOnView);
        Assert.That(shown.Errors, Is.Empty, Faults(shown.Errors));
        var tree = new WidgetTree(kinds);
        showing.Open(tree, new NamespacedId(Showing), new FixedAdvanceFontFace(), PixelSize);
        var list = DrawListFor(WidgetsOfTheArrivingScreen);
        var opening = new ScreenLibrary(kinds, new ViewModelTypes());
        var loadThread = 0;
        var faults = -1;
        var read = false;

        var loader = new ThreadOfItsOwn(() =>
        {
            loadThread = Environment.CurrentManagedThreadId;
            var load = ScreenPacks.Written(opening, arriving, APackOf(WidgetsOfTheArrivingScreen));
            faults = load.Errors.Length;
            Volatile.Write(ref read, true);
        });
        while (!Volatile.Read(ref read))
        {
            var startedDuringTheCheck = held.IsBeingChecked;
            tree.LayOut(AreaWidth, AreaHeight);
            list.StartFrame(tree.RectangleOf(WidgetTree.Root));
            tree.WriteDrawList(list);
            if (startedDuringTheCheck)
            {
                held.LetTheCheckGoOn();
            }
        }

        loader.Join();

        Assert.Multiple(() =>
        {
            Assert.That(loadThread, Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "the reading and checking ran on a thread of its own");
            Assert.That(held.AFrameWasDrawnMeanwhile, Is.True,
                "a whole frame was drawn between the start and the end of one widget's check");
            Assert.That(faults, Is.Zero, "the arriving screen was checked, not only parsed");
            Assert.That(opening.Screens.Select(screen => screen.Id.ToString()), Does.Contain(Arriving));
        });

        // The screen the load checked opens in the tree on view too, and holds every widget the file declared.
        opening.Open(tree, new NamespacedId(Arriving), new FixedAdvanceFontFace(), PixelSize);
        Assert.That(tree.Count - 1, Is.EqualTo(WidgetsOfTheArrivingScreen));
    }

    [Test]
    public void Open_IntoATreeOfItsOwnOnTheLoadingThread_DrawsWhatOpeningItOnTheFrameThreadDraws()
    {
        using var folder = TestFolder.Create();
        using var held = new HeldOpenType();
        held.LetTheCheckGoOn();
        var kinds = new WidgetTypes();
        kinds.Register(new NamespacedId("testmod:ui"), held);
        var screens = new ScreenLibrary(kinds, new ViewModelTypes());
        var elsewhere = new WidgetTree(kinds);

        var loader = new ThreadOfItsOwn(() =>
        {
            ScreenPacks.Written(screens, folder, APackOf(WidgetsOfTheArrivingScreen));
            screens.Open(elsewhere, new NamespacedId(Arriving), new FixedAdvanceFontFace(), PixelSize);
        });
        loader.Join();
        var here = new WidgetTree(kinds);
        screens.Open(here, new NamespacedId(Arriving), new FixedAdvanceFontFace(), PixelSize);
        var expected = Drawn(here);
        var drawn = Drawn(elsewhere);

        Assert.Multiple(() =>
        {
            Assert.That(elsewhere.Screen, Is.EqualTo(here.Screen));
            Assert.That(expected.GlyphRuns.Length, Is.GreaterThan(0), "the screen has text to draw");
            Assert.That(drawn.GlyphRuns.ToArray(), Is.EqualTo(expected.GlyphRuns.ToArray()));
            Assert.That(drawn.Glyphs.ToArray(), Is.EqualTo(expected.Glyphs.ToArray()));
        });
    }

    private static UiDrawList Drawn(WidgetTree tree)
    {
        var list = DrawListFor(WidgetsOfTheArrivingScreen);
        tree.LayOut(AreaWidth, AreaHeight);
        list.StartFrame(tree.RectangleOf(WidgetTree.Root));
        tree.WriteDrawList(list);
        return list;
    }

    // A screen of one column holding a text widget per row, which is the shape the scene opens at 5,000
    // (src/Economicon.Cli/ScreenOpenUnderLoad.cs) at a size a fast test can read. Its last row is of the kind
    // that holds the check open.
    private static string APackOf(int widgets)
    {
        var file = new StringBuilder("[\n  { \"type\": \"engine:screen\", \"id\": \"")
            .Append(Arriving)
            .Append("\" },\n  { \"type\": \"engine:widget\", \"id\": \"testpack.screens:body\", ")
            .Append("\"screen\": \"")
            .Append(Arriving)
            .Append("\", \"kind\": \"engine:column\"").Append(ABox).Append(" }");
        for (var widget = 1; widget < widgets; widget++)
        {
            file.Append(",\n  { \"type\": \"engine:widget\", \"id\": \"testpack.screens:row-")
                .Append(widget.ToString(CultureInfo.InvariantCulture))
                .Append("\", \"screen\": \"")
                .Append(Arriving)
                .Append("\", \"kind\": \"")
                .Append(widget == widgets - 1 ? "testmod:held-open" : "engine:text")
                .Append("\", \"holder\": \"testpack.screens:body\", \"text\": \"row\"")
                .Append(ABox)
                .Append(" }");
        }

        return file.Append("\n]\n").ToString();
    }

    // A widget no higher than nothing draws nothing, so every widget of the arriving screen asks for a box.
    private const string ABox = ", \"width\": { \"pixels\": 120 }, \"height\": { \"pixels\": 20 }";

    // Room for a background and a text run per widget, and five glyphs of text in each.
    private static UiDrawList DrawListFor(int widgets) =>
        new(new DrawQuad[widgets + 1], new DrawGlyphRun[widgets], new LaidOutGlyph[widgets * 5]);

    private static string Faults(IEnumerable<Content.ContentError> errors) =>
        string.Join("; ", errors.Select(fault => fault.Message));

    // A kind whose check stays open until a frame that started after it has been drawn whole. Counting the
    // frames that happen to land beside a load would ask how the PC shares its processor out; this asks only
    // whether a frame can be drawn while a load is under way.
    private sealed class HeldOpenType()
        : WidgetType(new NamespacedId("testmod:held-open")), IDisposable
    {
        private readonly ManualResetEventSlim _checking = new();
        private readonly ManualResetEventSlim _frameDrawn = new();

        public bool IsBeingChecked => _checking.IsSet;

        public bool AFrameWasDrawnMeanwhile { get; private set; }

        public void LetTheCheckGoOn() => _frameDrawn.Set();

        public void Dispose()
        {
            _checking.Dispose();
            _frameDrawn.Dispose();
        }

        // The arriving screen's widgets are written with a run of text, so this kind says it reads one.
        protected internal override WidgetFields FieldsItReads => WidgetFields.Text;

        protected internal override void ReportWhatItCannotUse(WrittenWidget written)
        {
            _checking.Set();
            AFrameWasDrawnMeanwhile = _frameDrawn.Wait(LongestWaitForAFrame);
        }

        protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 0;

        protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
        {
        }

        protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;
    }
}
