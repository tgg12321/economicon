// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The look and the wording a layout file names (goal work/m5-layout-files, T8): a widget carries a style
/// class the theme styles it by, a text widget names a text by ID and says the wording of the language in
/// use, and a class or a text nothing of the load declares is reported with its pack, file and line.
/// </summary>
public class ScreenLookTests
{
    private const int PixelSize = 13;

    private const string Screen = "testpack.screens:main";

    private const string Theme = "testpack.screens:look";

    /// <summary>The lines the three faults of a layout wrong in three ways were written on.</summary>
    private static readonly int[] TheLinesOfTheThreeFaults = [5, 5, 8];

    /// <summary>What the plain style of the text kind draws its glyphs in.</summary>
    private static readonly Rgba Plain = new(10, 20, 30, 255);

    /// <summary>What the <c>header</c> class of the same kind draws them in instead.</summary>
    private static readonly Rgba Header = new(200, 180, 0, 255);

    // A theme that styles the text kind plainly and under one class, two languages, and one text worded in
    // both of them: the look and the wording a layout file of these tests names.
    private const string TheLook = """
        [
          { "type": "engine:ui-theme", "id": "testpack.screens:look" },
          { "type": "engine:ui-style", "id": "testpack.screens:text",
            "theme": "testpack.screens:look", "widget": "engine:text", "foreground": "#0a141e" },
          { "type": "engine:ui-style", "id": "testpack.screens:text-header",
            "theme": "testpack.screens:look", "widget": "engine:text", "styleClass": "header",
            "foreground": "#c8b400" },
          { "type": "engine:ui-language", "id": "testpack.screens:english",
            "code": "en", "isDefault": true },
          { "type": "engine:ui-language", "id": "testpack.screens:french",
            "code": "fr", "isDefault": false },
          { "type": "engine:ui-text", "id": "testpack.screens:title-en",
            "text": "testpack.screens:title", "language": "en", "value": "Readings" },
          { "type": "engine:ui-text", "id": "testpack.screens:title-fr",
            "text": "testpack.screens:title", "language": "fr", "value": "Relevés" }
        ]
        """;

    // A screen of one text widget under the header class, saying a text by ID rather than a run of its own.
    private const string AStyledScreen = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:heading",
            "screen": "testpack.screens:main", "kind": "engine:text",
            "styleClass": "header", "says": "testpack.screens:title" }
        ]
        """;

    [Test]
    public void Build_AWidgetCarryingAStyleClass_IsStyledByTheThemeAsACodeBuiltOneOfTheSameClassIs()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var themes = new ThemeLibrary();
        var texts = TextPacks.Library(log);
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.WrittenWithTheLook(screens, themes, texts, folder, AStyledScreen, TheLook);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var view = new WarmthView();
        var tree = new WidgetTree();
        screens.Open(
            tree,
            new NamespacedId(Screen),
            new FixedAdvanceFontFace(),
            PixelSize,
            Bound(view, texts, out _));
        tree.Restyle(themes.Resolve(new NamespacedId(Theme)));
        var written = tree.ChildOf(WidgetTree.Root, 0);

        // The same widget added in code under the same class, which is what the file's look must match.
        var inCode = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Text),
            default,
            new TextWidget("Readings", new FixedAdvanceFontFace(), PixelSize),
            "header");

        Assert.Multiple(() =>
        {
            Assert.That(tree.StyleClassOf(written), Is.EqualTo("header"), "the class the file wrote");
            Assert.That(tree.StyleOf(written).Foreground, Is.EqualTo(Header), "the class's own colour");
            Assert.That(
                tree.StyleOf(written).Foreground,
                Is.EqualTo(tree.StyleOf(inCode).Foreground),
                "which is the colour a code-built widget of that class is drawn in");
        });
    }

    [Test]
    public void Build_AWidgetCarryingNoStyleClass_IsStyledByThePlainStyleOfItsKind()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var themes = new ThemeLibrary();
        var texts = TextPacks.Library(log);
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.WrittenWithTheLook(
            screens,
            themes,
            texts,
            folder,
            AStyledScreen.Replace("\"styleClass\": \"header\", ", "", StringComparison.Ordinal),
            TheLook);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree,
            new NamespacedId(Screen),
            new FixedAdvanceFontFace(),
            PixelSize,
            Bound(new WarmthView(), texts, out _));
        tree.Restyle(themes.Resolve(new NamespacedId(Theme)));
        var written = tree.ChildOf(WidgetTree.Root, 0);

        Assert.Multiple(() =>
        {
            Assert.That(tree.StyleClassOf(written), Is.Null);
            Assert.That(tree.StyleOf(written).Foreground, Is.EqualTo(Plain));
        });
    }

    [Test]
    public void Build_ATextWidgetNamingATextById_SaysTheWordingOfTheLanguageInUse()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var themes = new ThemeLibrary();
        var texts = TextPacks.Library(log);
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.WrittenWithTheLook(screens, themes, texts, folder, AStyledScreen, TheLook);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree,
            new NamespacedId(Screen),
            new FixedAdvanceFontFace(),
            PixelSize,
            Bound(new WarmthView(), texts, out var bound));
        var written = tree.StateOf<TextWidget>(tree.ChildOf(WidgetTree.Root, 0));

        Assert.That(written.Text, Is.EqualTo("Readings"), "the wording of the language in use");

        texts.Choose("fr");
        bound.Reword();

        Assert.That(
            written.Text,
            Is.EqualTo("Relevés"),
            "and the other language's wording once that language is in use, as a code-built screen rewords");
    }

    /// <summary>
    /// A mod's screens hand a game their <see cref="ScreenBindings"/> and no view model type of their own
    /// (<c>IPackScreens.Bindings</c>), so a game switching the language has to reword such a screen through
    /// that same handle.
    /// </summary>
    [Test]
    public void Reword_AScreenDrivenThroughItsBindingsAlone_SaysTheNewLanguagesWording()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var themes = new ThemeLibrary();
        var texts = TextPacks.Library(log);
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.WrittenWithTheLook(screens, themes, texts, folder, AStyledScreen, TheLook);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        var bindings = Bound(new WarmthView(), texts, out _);
        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, bindings);
        var written = tree.StateOf<TextWidget>(tree.ChildOf(WidgetTree.Root, 0));

        texts.Choose("fr");
        var reworded = bindings.Reword();

        Assert.Multiple(() =>
        {
            Assert.That(reworded, Is.EqualTo(1));
            Assert.That(written.Text, Is.EqualTo("Relevés"));
        });
    }

    [Test]
    public void Load_AWidgetNamingAStyleClassAndATextNothingDeclares_ReportsBothOfThemInOneRun()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var themes = new ThemeLibrary();
        var texts = TextPacks.Library(log);
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());

        var load = ScreenPacks.WrittenWithTheLook(screens, themes, texts, folder, """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:heading",
                "screen": "testpack.screens:main", "kind": "engine:text",
                "styleClass": "banner", "says": "testpack.screens:nothing-words-this" },
              { "type": "engine:widget", "id": "testpack.screens:go",
                "screen": "testpack.screens:main", "kind": "engine:button",
                "styleClass": "header" }
            ]
            """, TheLook);

        Assert.Multiple(() =>
        {
            Assert.That(
                Kinds(load),
                Is.EqualTo(new[]
                {
                    ContentErrorKind.StyleClassNothingStyles,
                    ContentErrorKind.TextNothingWords,
                    ContentErrorKind.StyleClassNothingStyles,
                }),
                Faults(load));
            Assert.That(
                load.Errors.Select(fault => fault.Where.Line),
                Is.EqualTo(TheLinesOfTheThreeFaults),
                "each at the line its own value was written on");
            Assert.That(load.Errors[0].Message, Does.Contain("banner"));
            Assert.That(load.Errors[1].Message, Does.Contain("testpack.screens:nothing-words-this"));
            Assert.That(
                load.Errors[2].Message,
                Does.Contain("engine:button"),
                "a class the theme sets on another kind styles nothing of this one");
        });
    }

    [Test]
    public void Load_AWidgetWrittenWithBothARunOfTextAndATextId_ReportsThatItSaysTwoThings()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var themes = new ThemeLibrary();
        var texts = TextPacks.Library(log);
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());

        var load = ScreenPacks.WrittenWithTheLook(screens, themes, texts, folder, """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:heading",
                "screen": "testpack.screens:main", "kind": "engine:text",
                "text": "Readings", "says": "testpack.screens:title" }
            ]
            """, TheLook);

        Assert.That(Kinds(load), Is.EqualTo(new[] { ContentErrorKind.FieldTheWidgetKindHasNot }), Faults(load));
    }

    /// <summary>
    /// A label is the run of text a button or a check box shows, so the kinds that keep one read the text
    /// it names by ID exactly as a text widget does: a game's own labels are worded per language, not
    /// written into the layout.
    /// </summary>
    [Test]
    public void Build_AButtonAndACheckboxNamingATextById_SayTheWordingOnTheirLabels()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var themes = new ThemeLibrary();
        var texts = TextPacks.Library(log);
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.WrittenWithTheLook(screens, themes, texts, folder, """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:go",
                "screen": "testpack.screens:main", "kind": "engine:button",
                "says": "testpack.screens:title" },
              { "type": "engine:widget", "id": "testpack.screens:shown",
                "screen": "testpack.screens:main", "kind": "engine:checkbox",
                "says": "testpack.screens:title" }
            ]
            """, TheLook);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree,
            new NamespacedId(Screen),
            new FixedAdvanceFontFace(),
            PixelSize,
            Bound(new WarmthView(), texts, out _));

        Assert.Multiple(() =>
        {
            Assert.That(
                tree.StateOf<ButtonWidget>(tree.ChildOf(WidgetTree.Root, 0)).Label.Text,
                Is.EqualTo("Readings"));
            Assert.That(
                tree.StateOf<CheckboxWidget>(tree.ChildOf(WidgetTree.Root, 1)).Label.Text,
                Is.EqualTo("Readings"));
        });
    }

    private static ScreenBindings Bound(WarmthView view, TextLibrary texts, out BoundValues<WarmthView> bound)
    {
        bound = new BoundValues<WarmthView>(view);
        return ScreenBindings.Of(
            ViewModelType.Of<WarmthView>(new NamespacedId(ScreenPacks.View)),
            bound,
            text: view.Text,
            truth: view.Truth,
            rows: view.Rows,
            gives: view.Give,
            whole: view.Whole,
            point: view.FixedPoint,
            texts: texts);
    }

    private static ContentErrorKind[] Kinds(ContentLoad load) =>
        [.. load.Errors.Select(fault => fault.Kind)];

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => $"{fault.Where.Line}:{fault.Kind} {fault.Message}"));
}
