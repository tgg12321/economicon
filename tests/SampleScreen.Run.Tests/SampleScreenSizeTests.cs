// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.Testing;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace SampleScreen.Run.Tests;

/// <summary>
/// One layout at every size: the sample's screen laid out at 1920x1080 on a display that scales nothing, at
/// 2560x1440 on one that scales by 4/3 and at 3840x2160 on one that scales by 2. All three are the same
/// 1920x1080 logical screen, so one layout file serves them all and the three trees are one tree. A player
/// who scales the interface up gets fewer logical units in the same picture instead, so the screen reflows.
/// Read off the widget tree as the control API answers it, with no window and no GPU anywhere.
/// </summary>
[TestFixture]
internal sealed class SampleScreenSizeTests
{
    /// <summary>The size the layout file is written in, which the other two are whole scales of.</summary>
    private const int FullHdWidth = 1920;

    private const int FullHdHeight = 1080;

    // How far apart two of the three layouts may put one edge of one widget, in logical units. The goal's own
    // tolerance; the three in fact agree exactly, because each is the same number of logical units across and
    // so nothing in them rounds.
    private const int OnePixel = 1;

    // The screen's heading and the container the list, the table and the chart sit in: two widgets whose
    // width is the screen's own, so a player scaling the interface up reflows both.
    private const string Heading = "samplescreen:heading";

    private const string LinesTab = "samplescreen:lines-tab";

    // The step button and the note about it: the one widget whose box the file's padding decides, which only
    // shows while the note is open.
    private const string StepButton = "samplescreen:step";

    private const string StepNote = "samplescreen:step-note";

    private PackSet _packs = null!;
    private FontLibrary _fonts = null!;
    private JsonLinesLog _log = null!;
    private MetricSampler _metrics = null!;
    private JobScheduler _jobs = null!;
    private World _world = null!;
    private ScreenView _view = null!;

    // A player who asked for the interface a quarter larger, on a display that scales nothing.
    private static UiScale OneAndAQuarter => UiScale.OfRatio(5, 4);

    [SetUp]
    public void OpenTheScreen()
    {
        _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        _metrics = new MetricSampler(8);
        _jobs = new JobScheduler(1);
        _packs = SampleScreenRun.OpenPacks(modded: false, SampleScreenRun.BesideTheProgram);
        var (screens, themes, _) = SampleScreenRun.TheScreensOf(_packs);
        _fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, _log.CreateLogger("engine:text"));
        var font = SampleScreenRun.TheFontOf(_packs, _fonts);
        _view = new ScreenView(
            screens,
            new NamespacedId(SampleScreenArguments.DefaultScreen),
            SampleScreenRun.TheFaceOf(_fonts, font),
            SampleScreenRun.PixelSize,
            SampleScreenModule.DefaultLines,
            SampleScreenModule.DefaultEntries,
            PublicationHandover<PublishedLine>.MinimumBufferCount,
            themes.Resolve(SampleScreenRun.ScreenTheme),
            () => Assert.Fail("The screen ordered a step from a test that wired none."));
        _world = new WorldBuilder([new SampleScreenModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, 8),
            Jobs = _jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleScreenModule.DefaultLines,
            TimedTickCapacity = 1,
        }.Build();
        _view.SubscribeToLines(_world);
        _view.SubscribeToEntries(_world);
        _view.SubscribeToTheRange(_world);

        // One publication taken, so the list, the table and the chart hold the rows and points a frame of the
        // real screen lays out: an empty screen would lay out the same at every size for the wrong reason.
        ScreenFrames.TakeTheNextTickOf(_world, _view);
    }

    [TearDown]
    public void CloseTheScreen()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _packs.Dispose();
        _log.Dispose();
    }

    [Test]
    public void LayOut_AtTheThreeSupportedSizes_HoldsTheSameWidgetsInTheSameOrderUnderTheSameHolders()
    {
        var atFullHd = this.ShapeAt(FullHdWidth, FullHdHeight, UiScale.One);
        var atQuadHd = this.ShapeAt(2560, 1440, UiScale.OfRatio(4, 3));
        var atUltraHd = this.ShapeAt(3840, 2160, UiScale.OfRatio(2, 1));

        Assert.Multiple(() =>
        {
            Assert.That(atQuadHd, Is.EqualTo(atFullHd), "2560x1440 at 4/3 holds another screen than 1920x1080");
            Assert.That(atUltraHd, Is.EqualTo(atFullHd), "3840x2160 at 2 holds another screen than 1920x1080");
        });
    }

    [Test]
    public void LayOut_AtTheThreeSupportedSizes_PutsEveryWidgetWithinOnePixelOfTheSameLogicalBox()
    {
        var atFullHd = this.BoxesAt(FullHdWidth, FullHdHeight, UiScale.One);
        var atQuadHd = this.BoxesAt(2560, 1440, UiScale.OfRatio(4, 3));
        var atUltraHd = this.BoxesAt(3840, 2160, UiScale.OfRatio(2, 1));

        Assert.Multiple(() =>
        {
            Assert.That(FarthestEdgeApart(atFullHd, atQuadHd), Is.LessThanOrEqualTo(OnePixel));
            Assert.That(FarthestEdgeApart(atFullHd, atUltraHd), Is.LessThanOrEqualTo(OnePixel));
        });
    }

    [Test]
    public void LayOut_AtTheSizeTheLayoutFileIsWrittenIn_BoxesEveryWidgetWhereThatFileSays()
    {
        var shape = this.ShapeAt(FullHdWidth, FullHdHeight, UiScale.One);
        var boxes = this.BoxesWritten(FullHdWidth, FullHdHeight, UiScale.One);

        // The note about the step button, with the pointer resting on it. A tooltip is laid out against the
        // screen rather than by the container holding it, so its own box is the one its kind reports, and it
        // is the one box the padding of the layout file decides.
        ScreenFrames.RestThePointerOn(_view, StepButton, FullHdWidth, FullHdHeight, UiScale.One);

        Golden.Verify($"{shape}{boxes}{StepNote} open {this.TheNoteAbout(StepNote)}\n", "SampleScreenLayout");
    }

    [Test]
    public void LayOut_AtAPlayerScaleOfOneAndAQuarter_ReflowsTheScreenAndKeepsEveryWidget()
    {
        var unscaled = this.BoxesAt(FullHdWidth, FullHdHeight, UiScale.One);
        var shape = this.ShapeAt(FullHdWidth, FullHdHeight, OneAndAQuarter);
        var scaled = this.BoxesAt(FullHdWidth, FullHdHeight, OneAndAQuarter);

        Assert.Multiple(() =>
        {
            Assert.That(
                shape,
                Is.EqualTo(this.ShapeAt(FullHdWidth, FullHdHeight, UiScale.One)),
                "a player scaling the interface changed which widgets the screen holds");
            Assert.That(scaled[Heading], Is.Not.EqualTo(unscaled[Heading]), "the heading did not reflow");
            Assert.That(scaled[LinesTab], Is.Not.EqualTo(unscaled[LinesTab]), "the first tab did not reflow");
        });
    }

    // The farthest apart two layouts put any one edge of any one widget, in logical units, or a failure
    // naming a widget one of them holds and the other does not.
    private static int FarthestEdgeApart(
        Dictionary<string, LaidOutRect> one, Dictionary<string, LaidOutRect> other)
    {
        Assert.That(other.Keys, Is.EquivalentTo(one.Keys), "the two layouts hold different widgets");
        var farthest = 0;
        foreach (var (id, box) in one)
        {
            var box2 = other[id];
            farthest = Math.Max(farthest, Math.Abs(box.X - box2.X));
            farthest = Math.Max(farthest, Math.Abs(box.Y - box2.Y));
            farthest = Math.Max(farthest, Math.Abs(box.Width - box2.Width));
            farthest = Math.Max(farthest, Math.Abs(box.Height - box2.Height));
        }

        return farthest;
    }

    // Where one note really stands, as its own kind reports it in the tree: the box the container holding a
    // tooltip gives it is not the box the tooltip is drawn in.
    private string TheNoteAbout(string id)
    {
        using var tree = TreeJson.Of(_view.Tree);
        var note = TreeJson.WidgetNamed(tree, id);
        return Written(new LaidOutRect(
            TreeJson.State(note, "x"),
            TreeJson.State(note, "y"),
            TreeJson.State(note, "width"),
            TreeJson.State(note, "height")));
    }

    private static string Written(LaidOutRect box) =>
        string.Create(CultureInfo.InvariantCulture, $"{box.X},{box.Y} {box.Width}x{box.Height}");

    // The widget tree laid out at one size and scale, as lines of "widget id under holder as kind": what the
    // screen holds, in the order it holds it, which widget holds which, and what kind each is. No boxes, so
    // two layouts of the same shape read the same however differently they box it.
    private string ShapeAt(int widthInPixels, int heightInPixels, UiScale scale)
    {
        _view.Draw(widthInPixels, heightInPixels, scale, TreeJson.ADrawList());
        using var tree = TreeJson.Of(_view.Tree);
        var shape = new StringBuilder();
        foreach (var widget in tree.RootElement.GetProperty("widgets").EnumerateArray())
        {
            shape.Append(CultureInfo.InvariantCulture, $"{widget.GetProperty("widget").GetInt32()} ")
                .Append(widget.GetProperty("id").GetString())
                .Append(CultureInfo.InvariantCulture, $" under {widget.GetProperty("parent").GetInt32()}")
                .Append(CultureInfo.InvariantCulture, $" as {widget.GetProperty("kind").GetString()}\n");
        }

        return shape.ToString();
    }

    // The same layout as lines of "id x,y widthxheight", in tree order, which is what the golden file freezes.
    private string BoxesWritten(int widthInPixels, int heightInPixels, UiScale scale)
    {
        _view.Draw(widthInPixels, heightInPixels, scale, TreeJson.ADrawList());
        using var tree = TreeJson.Of(_view.Tree);
        var boxes = new StringBuilder();
        foreach (var widget in tree.RootElement.GetProperty("widgets").EnumerateArray())
        {
            boxes.Append(widget.GetProperty("id").GetString())
                .Append(' ')
                .Append(Written(BoxOf(widget)))
                .Append('\n');
        }

        return boxes.ToString();
    }

    // Every widget's logical box, by ID, at one size and scale.
    private Dictionary<string, LaidOutRect> BoxesAt(int widthInPixels, int heightInPixels, UiScale scale)
    {
        _view.Draw(widthInPixels, heightInPixels, scale, TreeJson.ADrawList());
        using var tree = TreeJson.Of(_view.Tree);
        var boxes = new Dictionary<string, LaidOutRect>(StringComparer.Ordinal);
        foreach (var widget in tree.RootElement.GetProperty("widgets").EnumerateArray())
        {
            boxes[widget.GetProperty("id").GetString()!] = BoxOf(widget);
        }

        return boxes;
    }

    private static LaidOutRect BoxOf(System.Text.Json.JsonElement widget)
    {
        var bounds = widget.GetProperty("bounds");
        return new LaidOutRect(
            bounds.GetProperty("x").GetInt32(),
            bounds.GetProperty("y").GetInt32(),
            bounds.GetProperty("width").GetInt32(),
            bounds.GetProperty("height").GetInt32());
    }
}
