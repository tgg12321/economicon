// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The examples of <c>docs/formats/screen-styles.md</c>, loaded out of the page itself through the path a
/// pack author's own files take. The page tells a modder how to give a panel a margin and a backdrop and
/// what a field the widget's kind reads none of does; a field renamed or a rule changed in the engine must
/// turn these red rather than leave the page telling him to write something the load refuses.
/// </summary>
[TestFixture]
internal sealed class DocumentedPanelTests
{
    private const int PixelSize = 2;

    /// <summary>The pack the page's examples are written as, which the examples here are loaded as.</summary>
    private const string Pack = "sample";

    private const string Screen = "sample:workshops";

    private const string Theme = "sample:dusk";

    /// <summary>The margin the page's panel style names, in logical pixels.</summary>
    private const int Margin = 8;

    /// <summary>What the page's <c>#14141e</c> backdrop is drawn as: an opaque colour premultiplies to itself.</summary>
    private static readonly Rgba Backdrop = new(0x14, 0x14, 0x1e, 0xff);

    [Test]
    public void WriteDrawList_ThePanelOfTheDocumentation_PaintsItsBackdropAcrossItsWholeBox()
    {
        var list = OpenTheDocumentedPanel(out var tree);

        Assert.That(
            TheBackdrops(list),
            Is.EqualTo(new[] { tree.RectangleOf(tree.ChildOf(WidgetTree.Root, 0)) }),
            "the panel the page writes paints one backdrop, over the whole box the page says it covers");
    }

    [Test]
    public void LayOut_ThePanelOfTheDocumentation_HoldsItsTextTheMarginOffItsEdge()
    {
        OpenTheDocumentedPanel(out var tree);
        var panel = tree.RectangleOf(tree.ChildOf(WidgetTree.Root, 0));
        var heading = tree.RectangleOf(tree.ChildOf(tree.ChildOf(WidgetTree.Root, 0), 0));

        Assert.Multiple(() =>
        {
            Assert.That(heading.X - panel.X, Is.EqualTo(Margin), "the margin the page's panel style names");
            Assert.That(heading.Y - panel.Y, Is.EqualTo(Margin));
            Assert.That(
                panel.X + panel.Width - (heading.X + heading.Width),
                Is.EqualTo(Margin),
                "on the far side too, which is what keeps the text off the edge");
        });
    }

    /// <summary>
    /// The fault the page shows under <i>A field the widget's kind reads none of</i>, with the field named in
    /// it: a pack author who writes a margin on the widget rather than in the look reads the message the page
    /// quotes.
    /// </summary>
    [Test]
    public void Load_TheRefusedFieldOfTheDocumentation_NamesTheFieldAndTheKindThatReadsNoneOfIt()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var themes = new ThemeLibrary();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());

        var load = ScreenPacks.WrittenWithTheLook(
            screens,
            themes,
            TextPacks.Library(log),
            folder,
            Example("a field the kind reads none of"),
            Example("the look"),
            Pack);

        Assert.Multiple(() =>
        {
            Assert.That(
                load.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.FieldTheWidgetKindHasNot }));
            Assert.That(load.Errors[0].Message, Does.Contain("padding"));
            Assert.That(load.Errors[0].Message, Does.Contain("engine:column"));
        });
    }

    /// <summary>
    /// The page's two examples loaded as one pack and the screen opened under the theme they declare, which
    /// is what a game does with its own files.
    /// </summary>
    private static UiDrawList OpenTheDocumentedPanel(out WidgetTree tree)
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var themes = new ThemeLibrary();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.WrittenWithTheLook(
            screens, themes, TextPacks.Library(log), folder, Example("the screen"), Example("the look"), Pack);
        Assert.That(
            load.Errors.Select(fault => $"{fault.Where.Line}:{fault.Kind} {fault.Message}"),
            Is.Empty,
            "the page's own example must load as a pack author's files do");

        tree = new WidgetTree();
        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize);
        tree.Restyle(themes.Resolve(new NamespacedId(Theme)));
        tree.LayOut(500, 700);
        var list = new UiDrawList(new DrawQuad[32], new DrawGlyphRun[16], new LaidOutGlyph[256]);
        list.StartFrame(tree.RectangleOf(WidgetTree.Root));
        tree.WriteDrawList(list);
        return list;
    }

    private static LaidOutRect[] TheBackdrops(UiDrawList list) =>
        [.. list.Quads.ToArray().Where(quad => quad.Tint == Backdrop).Select(quad => quad.Rectangle)];

    /// <summary>
    /// The def file the page writes under that name: a fenced block of the page whose first line is the
    /// marker comment, read to the fence that closes it. The marker is a comment of the def file itself, so
    /// what the test loads is the text the page shows and not a copy of it.
    /// </summary>
    private static string Example(string name)
    {
        var page = Path.Combine(TheRepository(), "docs", "formats", "screen-styles.md");
        var marker = $"// example: {name}";
        var text = File.ReadAllText(page);
        var at = text.IndexOf(marker, StringComparison.Ordinal);
        if (at < 0)
        {
            throw new InvalidOperationException($"docs/formats/screen-styles.md shows no example '{name}'.");
        }

        var ends = text.IndexOf("```", at, StringComparison.Ordinal);
        return text[at..ends];
    }

    // The folder the repository's own files sit in, found from the test assembly's place inside it.
    private static string TheRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "docs", "formats")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new DirectoryNotFoundException("No folder above the tests holds docs/formats.");
    }
}
