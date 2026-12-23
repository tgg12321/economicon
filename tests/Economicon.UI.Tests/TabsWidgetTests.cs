// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The <c>engine:tabs</c> kind, read by its own state and by what it writes to a draw list, with no window
/// anywhere: the headers it lays out along its top, which of them a click chooses, and the one tab whose
/// content the screen lays out and draws. Every colour here comes from the looks the frame is given.
/// </summary>
[TestFixture]
internal sealed class TabsWidgetTests
{
    private const int Screen = 100;
    private const int PixelSize = 2;
    private const int HeaderHeight = 12;
    private const int HeaderPadding = 3;

    /// <summary>Both headers are three characters, so each is this wide at <see cref="PixelSize"/>.</summary>
    private const int HeaderWidth = (3 * PixelSize) + (2 * HeaderPadding);

    /// <summary>The fixed-advance face's line height, which is four pixel sizes.</summary>
    private const int LineHeight = 4 * PixelSize;

    /// <summary>
    /// A style for the tabs kind setting every colour it draws by, each one of its own, so a header drawn in
    /// the wrong state shows up as the wrong colour.
    /// </summary>
    private static readonly string Styled = Themes.Style(
        WidgetTree.Tabs,
        """
        "background": "#010101",
        "surface": "#020202",
        "accent": "#030303",
        "foreground": "#040404"
        """);

    private static readonly Rgba Strip = new(1, 1, 1, 255);
    private static readonly Rgba Header = new(2, 2, 2, 255);
    private static readonly Rgba ChosenHeader = new(3, 3, 3, 255);
    private static readonly Rgba Label = new(4, 4, 4, 255);

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private TabsWidget _tabs = null!;
    private int _widget;
    private int _first;
    private int _second;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(Styled));
        _tabs = new TabsWidget(
            ["one", "two"], HeaderHeight, HeaderPadding, new FixedAdvanceFontFace(), PixelSize);
        _widget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Tabs), new WidgetLayout { Grow = 1 }, _tabs);
        _first = AContentWidget("first");
        _second = AContentWidget("second");
        _list = new UiDrawList(new DrawQuad[16], new DrawGlyphRun[16], new LaidOutGlyph[128]);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void LayOut_TabsOfSeveralHeaders_PlacesThemLeftToRightAcrossTheTopOfItself()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_tabs.HeaderStrip, Is.EqualTo(new LaidOutRect(0, 0, Screen, HeaderHeight)));
            Assert.That(_tabs.HeaderOf(0), Is.EqualTo(new LaidOutRect(0, 0, HeaderWidth, HeaderHeight)));
            Assert.That(
                _tabs.HeaderOf(1), Is.EqualTo(new LaidOutRect(HeaderWidth, 0, HeaderWidth, HeaderHeight)));
        });
    }

    [Test]
    public void LayOut_TabsOfOneHeader_LaysThatOneOutAndGivesItsTabTheRest()
    {
        var tree = new WidgetTree();
        var tabs = new TabsWidget(
            ["only"], HeaderHeight, HeaderPadding, new FixedAdvanceFontFace(), PixelSize);
        var widget = tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.Tabs), new WidgetLayout { Grow = 1 }, tabs);
        var content = tree.Add(widget, tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });

        tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(tabs.TabCount, Is.EqualTo(1));
            Assert.That(
                tabs.HeaderOf(0),
                Is.EqualTo(new LaidOutRect(0, 0, (4 * PixelSize) + (2 * HeaderPadding), HeaderHeight)));
            Assert.That(
                tree.RectangleOf(content),
                Is.EqualTo(new LaidOutRect(0, HeaderHeight, Screen, Screen - HeaderHeight)));
        });
    }

    [Test]
    public void WriteDrawList_Tabs_PaintsItsStripThenEachHeaderAndTheLabelInsideIt()
    {
        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Rectangle, Is.EqualTo(_tabs.HeaderStrip), "the strip");
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(Strip));
            Assert.That(_list.Quads[1].Rectangle, Is.EqualTo(_tabs.HeaderOf(0)));
            Assert.That(_list.Quads[1].Tint, Is.EqualTo(ChosenHeader), "the first tab is chosen");
            Assert.That(_list.Quads[2].Rectangle, Is.EqualTo(_tabs.HeaderOf(1)));
            Assert.That(_list.Quads[2].Tint, Is.EqualTo(Header));
            Assert.That(_list.GlyphRuns[0].X, Is.EqualTo(HeaderPadding));
            Assert.That(_list.GlyphRuns[0].Y, Is.EqualTo((HeaderHeight - LineHeight) / 2));
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Label));
            Assert.That(_list.GlyphRuns[1].X, Is.EqualTo(HeaderWidth + HeaderPadding));
        });
    }

    [Test]
    public void ReportPointer_AClickOnAHeader_ChoosesThatTab()
    {
        Click(HeaderWidth + 2, 4);

        Assert.That(_tabs.Chosen, Is.EqualTo(1));
    }

    [Test]
    public void ReportPointer_AClickOnTheStripBesideEveryHeader_LeavesTheChosenTabAlone()
    {
        _tabs.Chosen = 1;

        Click(Screen - 2, 4);

        Assert.That(_tabs.Chosen, Is.EqualTo(1));
    }

    [Test]
    public void LayOut_Tabs_LaysOutTheChosenTabsContentAndNoOther()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_tree.WasLaidOutAgain(_first), Is.True);
            Assert.That(_tree.WasLaidOutAgain(_second), Is.False);
            Assert.That(
                _tree.RectangleOf(_first),
                Is.EqualTo(new LaidOutRect(0, HeaderHeight, Screen, Screen - HeaderHeight)));
        });
    }

    [Test]
    public void LayOut_AfterAnotherTabIsChosen_LaysOutThatTabsContentAndNoLongerTheOldOne()
    {
        _tabs.Chosen = 1;

        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.WasLaidOutAgain(_second), Is.True);
            Assert.That(_tree.WasLaidOutAgain(_first), Is.False);
            Assert.That(
                _tree.RectangleOf(_second),
                Is.EqualTo(new LaidOutRect(0, HeaderHeight, Screen, Screen - HeaderHeight)));
        });
    }

    [Test]
    public void WriteDrawList_Tabs_WritesTheChosenTabsContentAndNoOther()
    {
        Draw();

        // The strip, two headers and the chosen tab's own text: the other tab's text is not in the frame.
        Assert.That(_list.GlyphRuns.Length, Is.EqualTo(3));
        Assert.That(_list.GlyphRuns[2].Y, Is.EqualTo(HeaderHeight), "the chosen tab's content");
    }

    [Test]
    public void Chosen_ATabTheWidgetDoesNotHave_IsRefused()
    {
        Assert.That(() => _tabs.Chosen = 2, Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void LayOut_TabsWithFewerChildrenThanHeaders_IsRefusedNamingBoth()
    {
        var tree = new WidgetTree();
        var tabs = new TabsWidget(
            ["one", "two"], HeaderHeight, HeaderPadding, new FixedAdvanceFontFace(), PixelSize);
        var widget = tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.Tabs), new WidgetLayout { Grow = 1 }, tabs);
        tree.Add(widget, tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });

        Assert.That(
            () => tree.LayOut(Screen, Screen),
            Throws.InstanceOf<InvalidOperationException>()
                .With.Message.Contains("2").And.Message.Contains("1"));
    }

    [Test]
    public void TabsWidget_WithNoHeaderAtAll_IsRefused()
    {
        Assert.That(
            () => new TabsWidget([], HeaderHeight, HeaderPadding, new FixedAdvanceFontFace(), PixelSize),
            Throws.InstanceOf<ArgumentException>());
    }

    private int AContentWidget(string text)
    {
        var content = _tree.Add(
            _widget,
            _tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Grow = 1 },
            new TextWidget(text, new FixedAdvanceFontFace(), PixelSize));
        return content;
    }

    private void Draw()
    {
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral);
    }

    private void Click(int x, int y)
    {
        _tree.ReportPointer(
            new PointerFrame(x, y) { WentDown = true, WentUp = true });
    }
}
