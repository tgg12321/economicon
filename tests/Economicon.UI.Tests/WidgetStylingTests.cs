// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The style every widget of a screen is drawn from (goal work/m5-themes-text, T7): a tree carries the theme
/// a host resolved, each widget carries the number of the style of its own kind and style class, and a new
/// theme restyles the whole screen and lays it out again, because a theme sets sizes as well as colours.
/// </summary>
internal sealed class WidgetStylingTests
{
    private const string Plain = "testpack.themes:plain";
    private const string Dark = "testpack.themes:dark";
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int ScreenWidth = 200;
    private const int ScreenHeight = 100;

    private static readonly int[] ColumnWidths = [40];
    private static readonly string[] Names = ["Grain", "Iron"];

    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp() => _tree = new WidgetTree();

    [Test]
    public void StyleOf_AWidgetOfAScreenWithNoTheme_SetsNoFieldAtAll()
    {
        var table = TableIn(_tree);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Theme.Theme, Is.EqualTo(ResolvedTheme.Nothing.Theme));
            Assert.That(_tree.StyleNumberOf(table), Is.EqualTo(ResolvedTheme.NothingStyled));
            Assert.That(_tree.StyleOf(table).Background, Is.Null);
            Assert.That(_tree.StyleOf(table).Height, Is.Null);
        });
    }

    [Test]
    public void StyleOf_AWidgetOfAKindTheThemeStyles_IsThatKindsOwnStyle()
    {
        _tree.Restyle(Resolved(Plain));

        var table = TableIn(_tree);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.StyleOf(table).Background, Is.EqualTo(new Rgba(240, 240, 240, 255)));
            Assert.That(_tree.StyleOf(table).Height, Is.EqualTo(22));
            Assert.That(_tree.StyleClassOf(table), Is.Null);
        });
    }

    [Test]
    public void StyleOf_AWidgetCarryingAStyleClass_IsThatClassOverItsKind()
    {
        _tree.Restyle(Resolved(Plain));

        var table = TableIn(_tree, "header");

        Assert.Multiple(() =>
        {
            Assert.That(_tree.StyleOf(table).Foreground, Is.EqualTo(new Rgba(0, 0, 0, 255)), "the class");
            Assert.That(_tree.StyleOf(table).Height, Is.EqualTo(22), "the kind under it");
            Assert.That(_tree.StyleClassOf(table), Is.EqualTo("header"));
        });
    }

    [Test]
    public void StyleOf_AWidgetWhoseKindTheThemeDoesNotStyle_SetsNoFieldAtAll()
    {
        _tree.Restyle(Resolved(Plain));

        var text = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Grow = 1 },
            new TextWidget("stock", new FixedAdvanceFontFace(), PixelSize));

        Assert.Multiple(() =>
        {
            Assert.That(_tree.StyleNumberOf(text), Is.EqualTo(ResolvedTheme.NothingStyled));
            Assert.That(_tree.StyleOf(text).Foreground, Is.Null);
        });
    }

    [Test]
    public void Restyle_AThemeBuiltOnTheOneInUse_GivesEveryWidgetTheNewThemesStyle()
    {
        _tree.Restyle(Resolved(Plain));
        var table = TableIn(_tree);

        _tree.Restyle(Resolved(Dark));

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Theme.Theme, Is.EqualTo(new NamespacedId(Dark)));
            Assert.That(_tree.StyleOf(table).Background, Is.EqualTo(new Rgba(27, 27, 27, 255)));
        });
    }

    [Test]
    public void Restyle_AThemeThatStylesTheScreen_LaysTheWholeScreenOutAgain()
    {
        var table = TableIn(_tree);
        _tree.LayOut(ScreenWidth, ScreenHeight);
        var sweeps = _tree.StaleSweeps;

        _tree.Restyle(Resolved(Plain));
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.StaleSweeps, Is.EqualTo(sweeps + 1));
            Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(_tree.Count), "every widget, table included");
            Assert.That(table, Is.GreaterThan(WidgetTree.Root));
        });
    }

    [Test]
    public void Restyle_AThemeThatStylesNothingTheScreenShows_StillLaysItOutAgain()
    {
        TableIn(_tree);
        _tree.LayOut(ScreenWidth, ScreenHeight);

        _tree.Restyle(ResolvedTheme.Nothing);
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(_tree.Count));
    }

    [Test]
    public void LayOut_AColumnWhoseStyleSetsSpacing_PlacesItsChildrenByThatSpacing()
    {
        _tree.Restyle(Themes.Resolved(Themes.Style(
            WidgetTree.Column,
            """
            "gap": { "pixels": 7 },
            "padding": { "left": 3, "top": 5, "right": 3, "bottom": 0 }
            """)));
        var column = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Column), default);
        var first = _tree.Add(column, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 10 });
        var second = _tree.Add(column, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 10 });

        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            // The root is a column too, so the style's padding is taken off twice: once by the root and
            // once by the column inside it.
            Assert.That(_tree.RectangleOf(first).X, Is.EqualTo(6), "the style's left padding, twice");
            Assert.That(_tree.RectangleOf(first).Y, Is.EqualTo(10), "the style's top padding, twice");
            Assert.That(_tree.RectangleOf(second).Y, Is.EqualTo(10 + 10 + 7), "the style's gap under it");
        });
    }

    [Test]
    public void LayOut_AColumnTheScreenGaveAGapOfItsOwn_KeepsThatGapOverItsStyles()
    {
        _tree.Restyle(Themes.Resolved(
            Themes.Style(WidgetTree.Column, "\"gap\": { \"pixels\": 7 }")));
        var column = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Column), new WidgetLayout { Gap = 2 });
        _tree.Add(column, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 10 });
        var second = _tree.Add(column, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 10 });

        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.That(_tree.RectangleOf(second).Y, Is.EqualTo(12));
    }

    [Test]
    public void Clear_AScreenRebuiltUnderATheme_StillDrawsItsRootFromThatTheme()
    {
        _tree.Restyle(Themes.Resolved(
            Themes.Style(WidgetTree.Column, "\"gap\": { \"pixels\": 7 }")));

        _tree.Clear();
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 10 });
        var second = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 10 });
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.That(_tree.RectangleOf(second).Y, Is.EqualTo(17), "the root column's own gap of 7");
    }

    private static ResolvedTheme Resolved(string theme)
    {
        var themes = new ThemeLibrary();
        var load = ThemePacks.Loaded(themes, ThemePacks.CommittedPack);
        Assert.That(load.Errors, Is.Empty);
        return themes.Resolve(new NamespacedId(theme));
    }

    private static int TableIn(WidgetTree tree, string? styleClass = null) =>
        tree.Add(
            Trees.BodyUnderTheRoot(tree),
            tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Grow = 1 },
            new TableWidget(
                new WrittenRows([Names]), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize),
            styleClass: styleClass);
}
