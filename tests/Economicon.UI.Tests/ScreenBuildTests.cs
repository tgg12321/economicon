// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Opening a screen in two steps (goal work/m5-layout-files, T10): the widgets are built on any thread,
/// reading nothing a frame changes, and the frame thread binds them, which is when the view model is read.
/// What comes of the two is the screen <see cref="ScreenLibrary.Open"/> opens in one.
/// </summary>
public class ScreenBuildTests
{
    private const int PixelSize = 13;
    private const int AreaWidth = 640;
    private const int AreaHeight = 480;
    private const string Theme = "testpack.screens:look";

    private static readonly NamespacedId Screen = new("testpack.screens:main");

    // One widget for each way a file reads a view model, a text it says by ID, and a tooltip about another.
    private const string EveryBinding = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main", "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:note", "screen": "testpack.screens:main",
            "kind": "engine:tooltip", "belongsTo": "testpack.screens:place", "text": "Where",
            "widestLine": { "pixels": 80 } },
          { "type": "engine:widget", "id": "testpack.screens:place", "screen": "testpack.screens:main",
            "kind": "engine:text", "binding": "Place",
            "width": { "pixels": 200 }, "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:title", "screen": "testpack.screens:main",
            "kind": "engine:text", "says": "testpack.screens:heading",
            "width": { "pixels": 200 }, "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:freezing", "screen": "testpack.screens:main",
            "kind": "engine:checkbox", "text": "Freezing", "binding": "Freezing",
            "width": { "pixels": 200 }, "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:warm", "screen": "testpack.screens:main",
            "kind": "engine:button", "text": "Warm", "command": "warm",
            "width": { "pixels": 200 }, "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:readings", "screen": "testpack.screens:main",
            "kind": "engine:table", "binding": "Readings", "rowHeight": { "pixels": 20 },
            "columns": [ { "header": "Station", "width": 90 }, { "header": "Degrees", "width": 90 } ],
            "width": { "pixels": 200 }, "height": { "pixels": 100 } },
          { "type": "engine:widget", "id": "testpack.screens:degrees", "screen": "testpack.screens:main",
            "kind": "engine:bar-chart", "binding": "Readings", "column": { "index": 1 },
            "width": { "pixels": 200 }, "height": { "pixels": 80 } }
        ]
        """;

    private const string TheLook = """
        [
          { "type": "engine:ui-theme", "id": "testpack.screens:look" },
          { "type": "engine:ui-style", "id": "testpack.screens:text",
            "theme": "testpack.screens:look", "widget": "engine:text", "foreground": "#0a141e" },
          { "type": "engine:ui-style", "id": "testpack.screens:table",
            "theme": "testpack.screens:look", "widget": "engine:table", "foreground": "#c8b400" },
          { "type": "engine:ui-language", "id": "testpack.screens:english", "code": "en", "isDefault": true },
          { "type": "engine:ui-language", "id": "testpack.screens:french", "code": "fr", "isDefault": false },
          { "type": "engine:ui-text", "id": "testpack.screens:heading-en",
            "text": "testpack.screens:heading", "language": "en", "value": "Readings" },
          { "type": "engine:ui-text", "id": "testpack.screens:heading-fr",
            "text": "testpack.screens:heading", "language": "fr", "value": "Relevés" }
        ]
        """;

    private TestFolder _folder = null!;
    private JsonLinesLog _log = null!;
    private ThemeLibrary _themes = null!;
    private TextLibrary _texts = null!;
    private ScreenLibrary _screens = null!;
    private WarmthView _view = null!;

    [SetUp]
    public void LoadTheScreen()
    {
        _folder = TestFolder.Create();
        _log = TextPacks.Log();
        _themes = new ThemeLibrary();
        _texts = TextPacks.Library(_log);
        _screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        Loaded(EveryBinding);
        _view = new WarmthView { Place = "Rimehold" };
        _view.Readings.Take([Degrees(7, 3), Degrees(8, 1)]);
    }

    [TearDown]
    public void PutAway()
    {
        _log.Dispose();
        _folder.Dispose();
    }

    [Test]
    public void Bind_AfterEveryValueMovedSinceTheBuildOnAnotherThread_DrawsTheValuesOfNow()
    {
        var tree = new WidgetTree();
        var built = BuiltElsewhere(tree);

        // What a frame does while the screen is being built and before it takes it.
        _view.Place = "Stonewater";
        _view.Freezing = true;
        _view.Readings.Take([Degrees(7, 30), Degrees(8, 10), Degrees(9, 20)]);
        _texts.Choose("fr");
        built.Bind(Bindings(out var bound));

        Assert.Multiple(() =>
        {
            Assert.That(tree.Screen, Is.EqualTo(Screen));
            Assert.That(StateOf<TextWidget>(tree, "place").Text, Is.EqualTo("Stonewater"));
            Assert.That(StateOf<TextWidget>(tree, "title").Text, Is.EqualTo("Relevés"));
            Assert.That(StateOf<CheckboxWidget>(tree, "freezing").Checked, Is.True);
            Assert.That(StateOf<TableWidget>(tree, "readings").Rows.RowCount, Is.EqualTo(3));
            Assert.That(StateOf<BarChartWidget>(tree, "degrees").BarCount, Is.EqualTo(3));
            Assert.That(bound.Refresh(-1), Is.Zero, "nothing the binding read was already out of date");
            AssertDrawnAlike(tree, OpenedInOneGo());
        });
    }

    [Test]
    public void Bind_AScreenWhoseThemeChangedSinceItWasBuilt_DrawsItInTheThemeOfNow()
    {
        var tree = new WidgetTree();
        var built = BuiltElsewhere(tree);
        var look = _themes.Resolve(new NamespacedId(Theme));

        tree.Restyle(look);
        built.Bind(Bindings(out _));

        var opened = OpenedInOneGo();
        opened.Restyle(look);
        AssertDrawnAlike(tree, opened);
    }

    [Test]
    public void Bind_AScreenThatIsThenRestyledRewordedAndReloaded_FollowsEachAsAnOpenedOneDoes()
    {
        var tree = new WidgetTree();
        BuiltElsewhere(tree).Bind(Bindings(out var bound));
        _ = Drawn(tree);

        tree.Restyle(_themes.Resolve(new NamespacedId(Theme)));
        _texts.Choose("fr");
        bound.Reword();
        var opened = OpenedInOneGo();
        opened.Restyle(tree.Theme);
        AssertDrawnAlike(tree, opened);

        Loaded(EveryBinding.Replace("\"Freezing\", \"binding\"", "\"Frozen\", \"binding\"", StringComparison.Ordinal));
        BuiltElsewhere(tree).Bind(Bindings(out _));

        Assert.That(StateOf<CheckboxWidget>(tree, "freezing").Label.Text, Is.EqualTo("Frozen"));
        AssertDrawnAlike(tree, Restyled(OpenedInOneGo(), tree.Theme));
    }

    [Test]
    public void Bind_TheButtonsCommandAndTheTooltip_AreWiredAsAnOpenedScreensAre()
    {
        var tree = new WidgetTree();
        BuiltElsewhere(tree).Bind(Bindings(out var bound));

        Assert.Multiple(() =>
        {
            Assert.That(bound.Clicked(tree, At(tree, "warm")), Is.True);
            Assert.That(_view.Warmth, Is.EqualTo(1));
            Assert.That(tree.WidgetOf(StateOf<TooltipWidget>(tree, "note").Owner), Is.EqualTo(At(tree, "place")));
        });
    }

    [Test]
    public void LayOutAndWriteDrawList_AScreenBuiltAndNotYetBound_AreRefusedRatherThanDrawnBlank()
    {
        var tree = new WidgetTree();
        BuiltElsewhere(tree);

        Assert.Multiple(() =>
        {
            Assert.That(tree.Screen, Is.Null, "a tree shows no screen until it is bound");
            Assert.That(
                () => tree.LayOut(AreaWidth, AreaHeight),
                Throws.InvalidOperationException.With.Message.Contains("testpack.screens:main"));
            Assert.That(() => tree.WriteDrawList(DrawList()), Throws.InvalidOperationException);
        });
    }

    [Test]
    public void Bind_ASecondTimeOrAfterTheTreeWasEmptied_IsRefused()
    {
        var tree = new WidgetTree();
        var built = BuiltElsewhere(tree);
        built.Bind(Bindings(out _));
        Assert.That(() => built.Bind(Bindings(out _)), Throws.InvalidOperationException);

        var emptied = BuiltElsewhere(tree);
        tree.Clear();

        Assert.That(() => emptied.Bind(Bindings(out _)), Throws.InvalidOperationException);
        Assert.That(() => tree.LayOut(AreaWidth, AreaHeight), Throws.Nothing, "an emptied tree waits for nothing");
    }

    [Test]
    public void Bind_WithNoBindingsForAScreenThatNamesAViewModel_IsRefusedAndCanBeAskedAgain()
    {
        var tree = new WidgetTree();
        var built = BuiltElsewhere(tree);

        Assert.That(() => built.Bind(), Throws.ArgumentException.With.Message.Contains(ScreenPacks.View));

        built.Bind(Bindings(out _));
        Assert.That(StateOf<TextWidget>(tree, "place").Text, Is.EqualTo("Rimehold"));
    }

    /// <summary>
    /// A kind that says nothing about its state may read the view model for it, as every kind written before
    /// the two steps could, so its state waits for the frame thread. One that says it does not and then does is
    /// told so where it happened, rather than reading a view model from a thread it is not of.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void Build_AModsKindWhoseStateReadsTheViewModel_MakesItOnTheFrameThreadOrSaysWhatToDeclare(bool declared)
    {
        var kind = new RowReadingType(declared);
        var types = new WidgetTypes();
        types.Register(new NamespacedId("testpack.screens:ui"), kind);
        _screens = new ScreenLibrary(types, ScreenPacks.Views());
        Loaded("""
            [
              { "type": "engine:screen", "id": "testpack.screens:main", "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:rows", "screen": "testpack.screens:main",
                "kind": "testpack.screens:row-reading", "binding": "Readings" }
            ]
            """);
        var tree = new WidgetTree(types);

        if (!declared)
        {
            Assert.That(
                () => BuiltElsewhere(tree),
                Throws.InvalidOperationException.With.Message.Contains("StateReadsTheViewModel"));
            return;
        }

        var built = BuiltElsewhere(tree);
        Assert.That(kind.MadeOn, Is.Null, "nothing of the kind was made while the screen was built");
        built.Bind(Bindings(out _));

        Assert.That(kind.MadeOn, Is.EqualTo(Environment.CurrentManagedThreadId));
    }

    /// <summary>
    /// A new tree numbers its widgets from the start again, so the button of a reloaded screen has the very
    /// index and number the old screen's had: which command it gives is a matter of the tree too.
    /// </summary>
    [Test]
    public void Clicked_AButtonOfAReloadedScreenInATreeOfItsOwn_GivesItsOwnCommandAndNotTheOldOnes()
    {
        Loaded(AButtonGiving("warm"));
        var bindings = Bindings(out var bound);
        var before = new WidgetTree();
        BuiltElsewhere(before).Bind(bindings);
        Loaded(AButtonGiving("Cool"));
        var after = new WidgetTree();
        BuiltElsewhere(after).Bind(bindings);

        Assert.That(bound.Clicked(after, At(after, "go")), Is.True);
        Assert.That(_view.Warmth, Is.EqualTo(-1), "the button that says Cool cools");

        Assert.That(bound.Clicked(before, At(before, "go")), Is.True);
        Assert.That(_view.Warmth, Is.Zero, "and the old tree's own still warms");
    }

    private static string AButtonGiving(string command) => $$"""
        [
          { "type": "engine:screen", "id": "testpack.screens:main", "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:go", "screen": "testpack.screens:main",
            "kind": "engine:button", "text": "{{command}}", "command": "{{command}}" }
        ]
        """;

    private BuiltScreen BuiltElsewhere(WidgetTree tree)
    {
        BuiltScreen? built = null;
        new ThreadOfItsOwn(
            () => built = _screens.Build(tree, Screen, new FixedAdvanceFontFace(), PixelSize)).Join();
        return built!;
    }

    private WidgetTree OpenedInOneGo()
    {
        var tree = new WidgetTree();
        _screens.Open(tree, Screen, new FixedAdvanceFontFace(), PixelSize, Bindings(out _));
        return tree;
    }

    private static WidgetTree Restyled(WidgetTree tree, ResolvedTheme theme)
    {
        tree.Restyle(theme);
        return tree;
    }

    private void Loaded(string screens)
    {
        var load = ScreenPacks.WrittenWithTheLook(_screens, _themes, _texts, _folder, screens, TheLook);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.Message)));
    }

    private ScreenBindings Bindings(out BoundValues<WarmthView> bound)
    {
        bound = new BoundValues<WarmthView>(_view);
        return ScreenBindings.Of(
            ViewModelType.Of<WarmthView>(new NamespacedId(ScreenPacks.View)),
            bound,
            text: _view.Text,
            truth: _view.Truth,
            rows: _view.Rows,
            gives: _view.Give,
            texts: _texts);
    }

    private static Reading Degrees(long station, long degrees) => new() { Entity = station, Degrees = Fixed64.One * (int)degrees };

    private static int At(WidgetTree tree, string name) => tree.WidgetOf($"{ScreenPacks.Pack}:{name}");

    private static T StateOf<T>(WidgetTree tree, string name)
        where T : class =>
        tree.StateOf<T>(At(tree, name));

    private static UiDrawList DrawList() => new(new DrawQuad[256], new DrawGlyphRun[256], new LaidOutGlyph[4_096]);

    private static UiDrawList Drawn(WidgetTree tree)
    {
        var list = DrawList();
        tree.LayOut(AreaWidth, AreaHeight);
        list.StartFrame(tree.RectangleOf(WidgetTree.Root));
        tree.WriteDrawList(list);
        return list;
    }

    private static void AssertDrawnAlike(WidgetTree tree, WidgetTree opened)
    {
        var drawn = Drawn(tree);
        var expected = Drawn(opened);
        Assert.Multiple(() =>
        {
            Assert.That(expected.GlyphRuns.Length, Is.GreaterThan(4), "the screen has something to draw");
            Assert.That(drawn.Quads.ToArray(), Is.EqualTo(expected.Quads.ToArray()));
            Assert.That(drawn.GlyphRuns.ToArray(), Is.EqualTo(expected.GlyphRuns.ToArray()));
            Assert.That(drawn.Glyphs.ToArray(), Is.EqualTo(expected.Glyphs.ToArray()));
        });
    }

    private sealed class RowReadingType(bool declared)
        : WidgetType(new NamespacedId("testpack.screens:row-reading"))
    {
        public int? MadeOn { get; private set; }

        protected internal override bool StateReadsTheViewModel => declared && base.StateReadsTheViewModel;

        protected internal override BoundKind? ShowsBoundValue => BoundKind.Rows;

        protected internal override object? StateFrom(
            WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
        {
            var rows = binding.Rows();
            MadeOn = Environment.CurrentManagedThreadId;
            return rows;
        }

        protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 1;

        protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
        {
        }

        protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;
    }
}
