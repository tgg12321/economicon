// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The fill a container paints across its whole box, which a pack asks for by naming a backdrop in the style
/// of that container's kind and class. A container has no widget kind of its own to draw one, and every
/// shipped theme already sets a background on its containers, so a backdrop is drawn only where a style
/// names one: until a pack asks, no screen's picture changes.
/// </summary>
[TestFixture]
internal sealed class ContainerBackdropTests
{
    private const int Screen = 100;
    private const int PixelSize = 2;
    private const int PanelHeight = 40;
    private const int ButtonHeight = 20;

    /// <summary>The class a pack styles a panel by, which is a name a game picks and not the engine's.</summary>
    private const string Panel = "panel";

    private const string BackdropWritten = """
        "backdrop": "#1e2030"
        """;

    /// <summary>What <c>#1e2030</c> is drawn as: an opaque colour is premultiplied to itself.</summary>
    private static readonly Rgba Backdrop = new(0x1e, 0x20, 0x30, 0xff);

    private static readonly ResolvedTheme Panelled = Themes.Resolved(
        Themes.Style(WidgetTree.Column, BackdropWritten, Panel),
        Themes.Style(WidgetTree.Row, BackdropWritten, Panel),
        Themes.Style(WidgetTree.Scroll, BackdropWritten, Panel));

    private static readonly ResolvedTheme Bare = Themes.Resolved(
        Themes.Style(WidgetTree.Column, """
            "background": "#14141e"
            """, Panel));

    /// <summary>The pack a game's own look stands in as, and the pack standing in for a player's mod.</summary>
    private const string ModdedTheme = "testpack.themes:panelled";

    private const string ModPack = "testpack.themes-mod";

    private const string GameAlone = $$"""
        [
          { "type": "engine:ui-theme", "id": "{{ModdedTheme}}" },
          {
            "type": "engine:ui-style", "id": "testpack.themes:panelled-column",
            "theme": "{{ModdedTheme}}", "widget": "engine:column", "styleClass": "{{Panel}}",
            "padding": { "left": 6, "top": 6, "right": 6, "bottom": 6 }
          }
        ]
        """;

    private const string ModPatchingThePanel = """
        [
          {
            "type": "engine:ui-style", "id": "testpack.themes:panelled-column",
            "patch": { "backdrop": "#1e2030" }
          }
        ]
        """;

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Panelled);
        _list = new UiDrawList(new DrawQuad[32], new DrawGlyphRun[16], new LaidOutGlyph[128]);
    }

    [TestCase("engine:column")]
    [TestCase("engine:row")]
    [TestCase("engine:scroll")]
    public void WriteDrawList_AContainerWhoseStyleNamesABackdrop_FillsItsWholeBox(string kind)
    {
        var panel = AContainer(new NamespacedId(kind), Panel);
        AButtonIn(panel);
        LayOutAndWrite();

        Assert.That(TheBackdrops(), Is.EqualTo(new[] { _tree.RectangleOf(panel) }));
    }

    /// <summary>
    /// The whole box and not the content box: the margin a panel keeps round its text is inside the backdrop,
    /// which is what makes the text sit on the panel rather than beside it.
    /// </summary>
    [Test]
    public void WriteDrawList_AContainerWithAMarginAndABackdrop_FillsTheMarginToo()
    {
        var padded = Themes.Resolved(
            Themes.Style(WidgetTree.Column, $$"""
                {{BackdropWritten}},
                "padding": { "left": 6, "top": 6, "right": 6, "bottom": 6 }
                """, Panel));
        _tree.Restyle(padded);
        var panel = AContainer(WidgetTree.Column, Panel);
        AButtonIn(panel);
        LayOutAndWrite();

        Assert.Multiple(() =>
        {
            Assert.That(TheBackdrops(), Is.EqualTo(new[] { _tree.RectangleOf(panel) }));
            Assert.That(
                _tree.ContentBoxOf(panel),
                Is.Not.EqualTo(_tree.RectangleOf(panel)),
                "the panel does keep a margin, so the two boxes differ");
        });
    }

    /// <summary>
    /// What the drawing descent asks once a frame instead of asking each container: a theme no style of
    /// which names a backdrop answers that none does, so a screen of containers under a theme that paints no
    /// panels reads no style at all for them (work/panel-look, T5).
    /// </summary>
    [Test]
    public void NamesABackdrop_AThemeWhoseStyleNamesOne_IsTrueAndAThemeWithNoneSaysSo()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Panelled.NamesABackdrop, Is.True, "a theme whose panel class names one");
            Assert.That(Bare.NamesABackdrop, Is.False, "a theme whose containers only set a background");
            Assert.That(
                ResolvedTheme.Nothing.NamesABackdrop,
                Is.False,
                "and the theme a screen carries before a host gives it one");
        });
    }

    [Test]
    public void WriteDrawList_AContainerWhoseStyleNamesNoBackdrop_DrawsNothingOfItsOwn()
    {
        var plain = AContainer(WidgetTree.Column, styleClass: null);
        AButtonIn(plain);
        LayOutAndWrite();

        Assert.That(_list.Quads.Length, Is.EqualTo(1), "the button's face and nothing else");
    }

    /// <summary>
    /// A style class that sets a background and no backdrop draws nothing either, which is what keeps every
    /// shipped theme's picture as it was: they all set a background on their containers.
    /// </summary>
    [Test]
    public void WriteDrawList_AContainerStyledWithABackgroundAndNoBackdrop_DrawsNothingOfItsOwn()
    {
        _tree.Restyle(Bare);
        var panel = AContainer(WidgetTree.Column, Panel);
        AButtonIn(panel);
        LayOutAndWrite();

        Assert.That(_list.Quads.Length, Is.EqualTo(1), "the button's face and nothing else");
    }

    [Test]
    public void WriteDrawList_ABackdrop_IsWrittenBeforeWhatTheContainerSChildrenDraw()
    {
        var panel = AContainer(WidgetTree.Column, Panel);
        AButtonIn(panel);
        LayOutAndWrite();

        Assert.That(
            _list.Quads[0].Tint,
            Is.EqualTo(Backdrop),
            "the backdrop goes in first, so the children are drawn over it");
    }

    /// <summary>
    /// A panel a scroll container has moved half out of sight is cut by that container, as everything else
    /// inside it is: the backdrop carries the clip of the containers above it and not its own box.
    /// </summary>
    [Test]
    public void WriteDrawList_ABackdropInsideAScrollContainer_IsDrawnUnderTheClipAboveIt()
    {
        var scroll = AContainer(WidgetTree.Scroll, styleClass: null, height: ButtonHeight);
        var panel = _tree.Add(
            scroll,
            _tree.KindFor(WidgetTree.Column),
            new WidgetLayout { Height = PanelHeight },
            styleClass: Panel);
        AButtonIn(panel);
        LayOutAndWrite();

        Assert.That(
            _list.Clips[_list.Quads[0].Clip],
            Is.EqualTo(_tree.ContentBoxOf(scroll)),
            "the clip the scroll container gives its children");
    }

    /// <summary>
    /// The backdrop follows the theme in use, as every other value of a style does: a host that switches
    /// theme, or reloads the presentation and resolves the theme again, restyles the tree and the panel is
    /// painted in whatever the new theme says, or not painted at all.
    /// </summary>
    [Test]
    public void Restyle_ToAThemeThatNamesNoBackdrop_StopsDrawingIt()
    {
        var panel = AContainer(WidgetTree.Column, Panel);
        AButtonIn(panel);
        LayOutAndWrite();
        var painted = TheBackdrops().Length;

        _tree.Restyle(Bare);
        LayOutAndWrite();

        Assert.Multiple(() =>
        {
            Assert.That(painted, Is.EqualTo(1), "the first theme did paint it");
            Assert.That(TheBackdrops(), Is.Empty);
        });
    }

    [Test]
    public void Restyle_ToAThemeThatNamesABackdrop_StartsDrawingIt()
    {
        _tree.Restyle(Bare);
        var panel = AContainer(WidgetTree.Column, Panel);
        AButtonIn(panel);
        LayOutAndWrite();
        var bare = TheBackdrops().Length;

        _tree.Restyle(Panelled);
        LayOutAndWrite();

        Assert.Multiple(() =>
        {
            Assert.That(bare, Is.Zero, "the theme it was drawn in painted none");
            Assert.That(TheBackdrops(), Is.EqualTo(new[] { _tree.RectangleOf(panel) }));
        });
    }

    /// <summary>
    /// What an agent reads the feature by: a container drawing a backdrop says so in the screen's own state,
    /// so that whoever checks a panel without a window can tell one from a container that draws nothing.
    /// </summary>
    [Test]
    public void Take_AContainerDrawingABackdrop_ReportsThatItDoes()
    {
        var panel = AContainer(WidgetTree.Column, Panel);
        AButtonIn(panel);
        _tree.LayOut(Screen, Screen);
        var copy = new ScreenCopy();

        copy.Take(_tree, frame: 1);

        Assert.That(Fields.Of(copy, panel), Is.EqualTo("backdrop=true"));
    }

    [Test]
    public void Take_AContainerDrawingNoBackdrop_ReportsNothingAboutOne()
    {
        var plain = AContainer(WidgetTree.Column, styleClass: null);
        AButtonIn(plain);
        _tree.LayOut(Screen, Screen);
        var copy = new ScreenCopy();

        copy.Take(_tree, frame: 1);

        Assert.That(copy.FieldCountOf(plain), Is.Zero, "a container that paints nothing reports nothing");
    }

    /// <summary>
    /// A panel inside a tab nobody chose paints nothing, as everything else in that tab draws nothing: the
    /// backdrop is written on the same walk down the tree the rest of the screen is, and that walk never
    /// reaches the children of a tab that is not shown.
    /// </summary>
    [Test]
    public void WriteDrawList_APanelInsideATabNobodyChose_PaintsNothing()
    {
        var tabs = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Grow = 1 },
            new TabsWidget(["trade", "army"], ButtonHeight, 4, new FixedAdvanceFontFace(), PixelSize));
        var shown = _tree.Add(
            tabs, _tree.KindFor(WidgetTree.Column), new WidgetLayout { Grow = 1 }, styleClass: Panel);
        var hidden = _tree.Add(
            tabs, _tree.KindFor(WidgetTree.Column), new WidgetLayout { Grow = 1 }, styleClass: Panel);
        LayOutAndWrite();

        Assert.Multiple(() =>
        {
            Assert.That(TheBackdrops(), Is.EqualTo(new[] { _tree.RectangleOf(shown) }));
            Assert.That(_tree.IsShown(hidden), Is.False, "the second tab's panel is not on show");
        });
    }

    /// <summary>
    /// A mod reaches the backdrop as it reaches every other value of a style: a pack with no code in it
    /// patches the game's own panel style, and the panels the game already draws are painted. Loaded the way
    /// a player's mod folder is, so nothing here is a path only the engine's own packs have.
    /// </summary>
    [Test]
    public void Load_AModPatchingThePanelStyle_PaintsTheBackdropItNames()
    {
        var panel = AContainer(WidgetTree.Column, Panel);
        AButtonIn(panel);
        _tree.Restyle(ThemeOf(GameAlone));
        LayOutAndWrite();
        var game = TheBackdrops().Length;

        _tree.Restyle(ThemeOf(GameAlone, ModPatchingThePanel));
        LayOutAndWrite();

        Assert.Multiple(() =>
        {
            Assert.That(game, Is.Zero, "the game's own pack paints none");
            Assert.That(TheBackdrops(), Is.EqualTo(new[] { _tree.RectangleOf(panel) }));
        });
    }

    /// <summary>
    /// A list with no room left for the backdrop says which widget needed it, as the focus mark does, rather
    /// than running off the end of the array a frame writes into.
    /// </summary>
    [Test]
    public void WriteDrawList_ABackdropTheListHasNoRoomFor_SaysSoRatherThanWritingPastTheList()
    {
        var full = new UiDrawList(new DrawQuad[1], new DrawGlyphRun[8], new LaidOutGlyph[64]);
        var panel = AContainer(WidgetTree.Column, Panel);
        AButtonIn(panel);
        _tree.LayOut(Screen, Screen);
        full.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        full.AddQuad(new LaidOutRect(0, 0, 1, 1), Backdrop);

        var refused = Assert.Throws<InvalidOperationException>(() => _tree.WriteDrawList(full));

        Assert.That(refused!.Message, Does.Contain("backdrop"));
    }

    // Two packs loaded in order, the second depending on the first, which is how a mod says it comes after
    // what it patches, and the theme they declare resolved out of the library they were loaded into.
    private static ResolvedTheme ThemeOf(params string[] defs)
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();
        var packs = defs.Select((each, at) => (at == 0 ? ThemePacks.Pack : ModPack, each)).ToArray();
        var load = ThemePacks.Written(themes, folder, packs);
        Assert.That(load.Errors, Is.Empty, "the packs a test writes are loaded as a modder's are");
        return themes.Resolve(new NamespacedId(ModdedTheme));
    }

    private int AContainer(NamespacedId kind, string? styleClass, int height = PanelHeight) =>
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(kind),
            new WidgetLayout { Height = height },
            styleClass: styleClass);

    private void AButtonIn(int holder) => _tree.Add(
        holder,
        _tree.KindFor(WidgetTree.Button),
        new WidgetLayout { Height = ButtonHeight },
        new ButtonWidget("buy", new FixedAdvanceFontFace(), PixelSize));

    private void LayOutAndWrite()
    {
        _tree.LayOut(Screen, Screen);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
    }

    private LaidOutRect[] TheBackdrops() =>
        [.. _list.Quads.ToArray().Where(quad => quad.Tint == Backdrop).Select(quad => quad.Rectangle)];
}
