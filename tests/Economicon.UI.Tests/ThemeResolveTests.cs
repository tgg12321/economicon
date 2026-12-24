// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Resolving a widget's style out of a theme (goal work/m5-themes-text, T2): the style of its widget kind,
/// the style class laid over that field by field, and the theme this one is built on under both. Resolving
/// happens once per theme change into dense arrays, so a frame reads a style by its number and never looks
/// one up by text.
/// </summary>
public class ThemeResolveTests
{
    private const string Plain = "testpack.themes:plain";

    private const string Dark = "testpack.themes:dark";

    private static readonly NamespacedId NoWidgetStyles = new("testpack.themes:dial");

    [Test]
    public void Resolve_AWidgetKindWithNoClass_TakesTheStyleOfThatKind()
    {
        var theme = Resolved(Plain);

        var column = theme.Style(theme.StyleOf(WidgetTree.Column, null));

        Assert.Multiple(() =>
        {
            Assert.That(column.Gap, Is.EqualTo(6));
            Assert.That(column.MainAlignment, Is.EqualTo(MainAlignment.Start));
            Assert.That(column.CrossAlignment, Is.EqualTo(CrossAlignment.Stretch));
            Assert.That(column.Background, Is.Null, "a column's style sets no colour");
        });
    }

    [Test]
    public void Resolve_AStyleClassOverAKind_TakesTheFieldsTheClassSets()
    {
        var theme = Resolved(Plain);

        var header = theme.Style(theme.StyleOf(WidgetTree.Table, "header"));

        Assert.Multiple(() =>
        {
            Assert.That(header.Foreground, Is.EqualTo(new Rgba(0, 0, 0, 255)));
            Assert.That(header.HoveredSurface, Is.EqualTo(new Rgba(64, 64, 64, 255)));
            Assert.That(header.FontSize, Is.EqualTo(16));
        });
    }

    [Test]
    public void Resolve_AClassThatSetsSomeFields_TakesTheRestFromTheKindsOwnStyle()
    {
        var theme = Resolved(Plain);

        var header = theme.Style(theme.StyleOf(WidgetTree.Table, "header"));

        Assert.Multiple(() =>
        {
            Assert.That(header.Background, Is.EqualTo(new Rgba(240, 240, 240, 255)));
            Assert.That(header.Surface, Is.EqualTo(new Rgba(255, 255, 255, 255)));
            Assert.That(
                header.DisabledSurface,
                Is.EqualTo(new Rgba(208, 208, 208, 255)),
                "a state colour the class leaves out comes from the kind's own style");
            Assert.That(header.Height, Is.EqualTo(22));
            Assert.That(header.Padding, Is.EqualTo(new Padding(8, 4, 8, 4)));
            Assert.That(header.Font, Is.EqualTo(new NamespacedId("testpack.themes:body")));
        });
    }

    [Test]
    public void Resolve_AClassNoStyleOfTheKindNames_TakesThePlainStyleOfTheKind()
    {
        var theme = Resolved(Plain);

        var missing = theme.StyleOf(WidgetTree.Table, "footer");

        Assert.That(missing, Is.EqualTo(theme.StyleOf(WidgetTree.Table, null)));
    }

    [Test]
    public void Resolve_AThemeBuiltOnAnother_TakesTheFieldsItSetsAndTheRestFromUnderIt()
    {
        var theme = Resolved(Dark);

        var table = theme.Style(theme.StyleOf(WidgetTree.Table, null));

        Assert.Multiple(() =>
        {
            Assert.That(table.Background, Is.EqualTo(new Rgba(27, 27, 27, 255)), "the dark theme's own");
            Assert.That(table.Surface, Is.EqualTo(new Rgba(128, 128, 128, 128)));
            Assert.That(table.Foreground, Is.EqualTo(new Rgba(230, 230, 230, 255)));
            Assert.That(table.FontSize, Is.EqualTo(14), "from the theme under it");
            Assert.That(table.Padding, Is.EqualTo(new Padding(8, 4, 8, 4)));
            Assert.That(table.Font, Is.EqualTo(new NamespacedId("testpack.themes:body")));
        });
    }

    [Test]
    public void Resolve_AThemeSettingAFieldAClassUnderItSet_TakesTheThemeBuiltOnTop()
    {
        var theme = Resolved(Dark);

        var header = theme.Style(theme.StyleOf(WidgetTree.Table, "header"));

        Assert.Multiple(() =>
        {
            Assert.That(
                header.Foreground,
                Is.EqualTo(new Rgba(230, 230, 230, 255)),
                "the dark theme is built over the whole theme under it, classes included");
            Assert.That(header.FontSize, Is.EqualTo(16), "which it leaves alone");
        });
    }

    [Test]
    public void Resolve_AWidgetKindNoStyleNames_IsTheStyleWithNothingSet()
    {
        var theme = Resolved(Plain);

        var nothing = theme.StyleOf(NoWidgetStyles, "header");

        Assert.That(nothing, Is.EqualTo(ResolvedTheme.NothingStyled));
        Assert.Multiple(() =>
        {
            Assert.That(theme.Style(nothing).Background, Is.Null);
            Assert.That(theme.Style(nothing).FontSize, Is.Null);
        });
    }

    [Test]
    public void Resolve_AValueOfAResolvedStyle_SaysTheStyleAndThePackItCameFrom()
    {
        var theme = Resolved(Dark);

        var header = theme.StyleOf(WidgetTree.Table, "header");

        Assert.Multiple(() =>
        {
            Assert.That(
                theme.SourceOf(header, StyleField.Foreground)?.Id,
                Is.EqualTo(new NamespacedId("testpack.themes:dark-table")));
            Assert.That(
                theme.SourceOf(header, StyleField.FontSize)?.Id,
                Is.EqualTo(new NamespacedId("testpack.themes:plain-table-header")));
            Assert.That(
                theme.SourceOf(header, StyleField.Padding)?.Where.Pack, Is.EqualTo("testpack.themes"));
            Assert.That(
                theme.SourceOf(header, StyleField.Padding)?.Where.Path, Is.EqualTo("defs/themes.json"));
            Assert.That(theme.SourceOf(header, StyleField.Accent)?.Where.Line, Is.GreaterThan(0));
            Assert.That(theme.SourceOf(header, StyleField.Gap), Is.Null, "no style of a table sets a gap");
        });
    }

    [Test]
    public void Resolve_TwoStylesOfOneSlot_TakesTheLaterOneInLoadOrder()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();
        var load = ThemePacks.Written(
            themes,
            folder,
            ("testpack.themes", """
                [
                  { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
                  {
                    "type": "engine:ui-style",
                    "id": "testpack.themes:plain-table",
                    "theme": "testpack.themes:plain",
                    "widget": "engine:table",
                    "background": "#f0f0f0",
                    "height": { "pixels": 22 }
                  }
                ]
                """),
            ("testpack.restyle", """
                [
                  {
                    "type": "engine:ui-style",
                    "id": "testpack.restyle:its-own-table",
                    "theme": "testpack.themes:plain",
                    "widget": "engine:table",
                    "background": "#102030"
                  }
                ]
                """));
        Assert.That(load.Errors, Is.Empty);

        var theme = themes.Resolve(new NamespacedId(Plain));

        var table = theme.StyleOf(WidgetTree.Table, null);
        Assert.Multiple(() =>
        {
            Assert.That(theme.Style(table).Background, Is.EqualTo(new Rgba(16, 32, 48, 255)));
            Assert.That(
                theme.SourceOf(table, StyleField.Background)?.Id,
                Is.EqualTo(new NamespacedId("testpack.restyle:its-own-table")));
            Assert.That(theme.Style(table).Height, Is.EqualTo(22), "which the later style leaves alone");
        });
    }

    [Test]
    public void Resolve_AThemeNoPackDeclares_SaysSoAndNamesTheThemesThereAre()
    {
        var themes = new ThemeLibrary();
        ThemePacks.Loaded(themes, ThemePacks.CommittedPack);

        var refused = Assert.Throws<ArgumentException>(
            () => themes.Resolve(new NamespacedId("testpack.themes:midnight")));

        Assert.That(refused!.Message, Does.Contain(Plain).And.Contain(Dark));
    }

    [Test]
    public void Resolve_EveryWidgetKindAndClassTheThemeStyles_IsOneStyleOfItsOwn()
    {
        var theme = Resolved(Dark);

        Assert.That(
            theme.Count,
            Is.EqualTo(6),
            "nothing styled, a table, its header class, a column, the focus mark and a line chart");
        Assert.Multiple(() =>
        {
            Assert.That(theme.Theme, Is.EqualTo(new NamespacedId(Dark)));
            Assert.That(theme.WidgetOf(ResolvedTheme.NothingStyled), Is.EqualTo(default(NamespacedId)));
            Assert.That(
                theme.WidgetOf(theme.StyleOf(WidgetTree.Table, "header")), Is.EqualTo(WidgetTree.Table));
            Assert.That(
                theme.StyleClassOf(theme.StyleOf(WidgetTree.Table, "header")), Is.EqualTo("header"));
            Assert.That(theme.StyleClassOf(theme.StyleOf(WidgetTree.Table, null)), Is.Null);
        });
    }

    /// <summary>
    /// The arrays a resolved theme keeps one entry of per style and field are sized from the last member of
    /// the enum, so a field appended after it would be read past their end rather than refused by the
    /// compiler. This is what says so.
    /// </summary>
    [Test]
    public void FieldCount_TheFieldsAStyleHas_CountsEveryMemberOfTheEnum() =>
        Assert.That(Enum.GetValues<StyleField>(), Has.Length.EqualTo(ResolvedTheme.FieldCount));

    private static ResolvedTheme Resolved(string theme)
    {
        var themes = new ThemeLibrary();
        var load = ThemePacks.Loaded(themes, ThemePacks.CommittedPack);
        Assert.That(load.Errors, Is.Empty);
        return themes.Resolve(new NamespacedId(theme));
    }
}
