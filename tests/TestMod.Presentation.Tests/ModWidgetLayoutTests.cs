// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// A C# mod's own widget kind used by ID in its own pack's layout file (goal.md of work/m5-layout-files,
/// <i>Done when</i>: "A C# mod's widget works in a file"): the pack committed under
/// <c>testmods/packs/testpack-mod-screens</c> names <see cref="WarmthBarType.Kind"/> on one of its widgets
/// and writes that widget's own property under the def type the mod declares for it. The bar is built, bound
/// and laid out down the path an engine kind's widget goes down, and no file the engine ships names either.
/// </summary>
[TestFixture]
public class ModWidgetLayoutTests
{
    /// <summary>The screen the mod's own pack declares.</summary>
    private const string Screen = "testmod.floor:warmth";

    /// <summary>The one def file that pack writes its screen in.</summary>
    private const string Defs = "defs/screens.json";

    private const int PixelSize = 13;

    /// <summary>The warmth the committed file asks the bar to be full at.</summary>
    private const long Warmest = 20;

    /// <summary>What the file asks the bar to be, in logical pixels.</summary>
    private const int BarWidth = 160;

    private const int BarHeight = 24;

    private WidgetTypes _types = null!;
    private WidgetTree _tree = null!;
    private FixedAdvanceFontFace _face = null!;
    private FloorScreens _floor = null!;
    private ThemeLibrary _themes = null!;
    private JsonLinesLog _log = null!;

    [SetUp]
    public void SetUp()
    {
        _types = WarmthBarType.RegisteredBesideTheEngineKinds();
        _tree = new WidgetTree(_types);
        _face = new FixedAdvanceFontFace();
        _floor = new FloorScreens();
        _themes = new ThemeLibrary();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
    }

    [TearDown]
    public void TearDown() => _log.Dispose();

    [Test]
    public void Load_TheModsOwnPackNamingItsOwnWidgetKind_BuildsThatKindOnTheScreenItDeclares()
    {
        var screens = Library();

        var load = Load(screens);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        screens.Open(_tree, new NamespacedId(Screen), _face, PixelSize, this.Bound());
        var bar = TheBar();
        Assert.Multiple(() =>
        {
            Assert.That(
                _tree.IdOfKind(_tree.KindOf(bar)),
                Is.EqualTo(WarmthBarType.Kind),
                "the widget is of the kind the mod registered, named by its ID in the file");
            Assert.That(
                _tree.StateOf<WarmthBar>(bar).PixelSize,
                Is.EqualTo(PixelSize),
                "and its state was built by the kind itself, off the font the screen opened with");
        });
    }

    /// <summary>
    /// A mod builds its screen off the frame through the same two calls a game does, and its own kind has its
    /// bar made there too, because the kind says it reads no view model.
    /// </summary>
    [Test]
    public void Build_TheModsScreenOnAnotherThread_MakesItsOwnBarThereAndTheFrameOnlyBindsIt()
    {
        var screens = Library();
        Assert.That(Load(screens).Errors, Is.Empty);
        BuiltScreen? built = null;
        var loading = new Thread(
            () => built = screens.Build(_tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize));
        loading.Start();
        loading.Join();
        var bar = _tree.StateOf<WarmthBar>(TheBar());

        built!.Bind(this.Bound());
        _tree.LayOut(400, 200);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.StateOf<WarmthBar>(TheBar()), Is.SameAs(bar), "the bar the other thread made");
            Assert.That(_tree.Screen, Is.EqualTo(new NamespacedId(Screen)));
        });
    }

    /// <summary>
    /// The property the engine has no name for reaches the kind through the same member an engine kind's
    /// properties arrive in (<c>WidgetType.StateFrom</c>): the bar is full at the warmth its own def type
    /// wrote and at no other, which a click at the bar's right-hand end reads back.
    /// </summary>
    [Test]
    public void Load_AWarmthBarWrittenUnderTheModsOwnDefType_IsFullAtTheWarmthThatFileAsks()
    {
        var screens = Library();
        Assert.That(Load(screens).Errors, Is.Empty);

        screens.Open(_tree, new NamespacedId(Screen), _face, PixelSize, this.Bound());

        var bar = _tree.StateOf<WarmthBar>(TheBar());
        bar.WarmTo(BarWidth, BarWidth);
        Assert.That(bar.Warmth, Is.EqualTo(Warmest));
    }

    [Test]
    public void Load_TheModsOwnWidgetInAFile_IsLaidOutInTheBoxThatFileAsksFor()
    {
        var screens = Library();
        Assert.That(Load(screens).Errors, Is.Empty);
        screens.Open(_tree, new NamespacedId(Screen), _face, PixelSize, this.Bound());

        _tree.LayOut(400, 200);

        var box = _tree.RectangleOf(TheBar());
        Assert.Multiple(() =>
        {
            Assert.That(box.Width, Is.EqualTo(BarWidth));
            Assert.That(box.Height, Is.EqualTo(BarHeight));
        });
    }

    /// <summary>
    /// A kind only the mod knows cannot be reported by the engine, so the kind reports for itself: a widget
    /// of this kind written under the engine's own def type carries no warmth to be full at, and the load
    /// says so at the pack, file and line the entry is on.
    /// </summary>
    [Test]
    public void Load_AWarmthBarWrittenUnderTheEnginesOwnDefType_ReportsThatItCarriesNoWarmestAtItsOwnLine()
    {
        using var folder = TestFolder.Create();
        var screens = Library();

        var load = Written(screens, folder, """
            [
              { "type": "engine:screen", "id": "testpack.bars:screen" },
              { "type": "engine:widget", "id": "testpack.bars:bar",
                "screen": "testpack.bars:screen", "kind": "testmod:warmth-bar" }
            ]
            """);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.MissingField));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo(WrittenPack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Defs));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(3));
            Assert.That(
                load.Errors[0].Message,
                Does.Contain(WarmthBarType.WidgetDefType.ToString()),
                "and it names the def type that carries the property, which is the mod's own");
        });
    }

    /// <summary>
    /// A bar with no warmth to be full at has no share of itself to fill, and the kind refuses it at load
    /// rather than when the screen opens: a bad pack fails loudly where it is read
    /// (.claude/rules/moddability.md).
    /// </summary>
    [Test]
    public void Load_AWarmthBarFullAtNoWarmthAtAll_ReportsThatWarmthAsOneNoBarCanBeFullAt()
    {
        using var folder = TestFolder.Create();
        var screens = Library();

        var load = Written(screens, folder, """
            [
              { "type": "engine:screen", "id": "testpack.bars:screen" },
              { "type": "testmod:warmth-bar-widget", "id": "testpack.bars:bar",
                "screen": "testpack.bars:screen", "kind": "testmod:warmth-bar", "warmest": 0 }
            ]
            """);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo(WrittenPack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Defs));
            Assert.That(
                load.Errors[0].Where.Line,
                Is.EqualTo(4),
                "at the line the warmth itself is written on, not at the entry's");
            Assert.That(load.Errors[0].Message, Does.Contain("0"));
        });
    }

    /// <summary>
    /// The kinds a modder may name are the engine's and whatever code a load brought beside them, so the
    /// fault for a kind nothing registered lists the mod's own kinds too.
    /// </summary>
    [Test]
    public void Load_ALayoutNamingAKindNothingRegistered_ReportsItAndNamesTheModsOwnKindsAmongTheRegistered()
    {
        using var folder = TestFolder.Create();
        var screens = Library();

        var load = Written(screens, folder, """
            [
              { "type": "engine:screen", "id": "testpack.bars:screen" },
              { "type": "engine:widget", "id": "testpack.bars:bar",
                "screen": "testpack.bars:screen", "kind": "testmod:warmth-barr" }
            ]
            """);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.UnknownWidgetKind));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo(WrittenPack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Defs));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(4));
            Assert.That(load.Errors[0].Message, Does.Contain(WarmthBarType.Kind.ToString()));
            Assert.That(load.Errors[0].Message, Does.Contain(OrderSlipType.Kind.ToString()));
            Assert.That(
                load.Errors[0].Message,
                Does.Contain(WidgetTree.Text.ToString()),
                "beside the engine's own, so a modder reads every kind this game has from the one message");
        });
    }

    /// <summary>The pack a written layout of these tests is read from.</summary>
    private const string WrittenPack = "testpack.bars";

    // The library a game's own load hands the mod: the mod's view model registered before the load, because
    // the screen its pack declares is written against it, and its own widget kinds beside the engine's.
    private ScreenLibrary Library()
    {
        var views = new ViewModelTypes();
        _floor.Register(views);
        return new ScreenLibrary(_types, views);
    }

    /// <summary>What the widgets of the mod's own screen are bound through, of the mod's own view model.</summary>
    private ScreenBindings Bound() => _floor.Bindings(new TextLibrary(_log.CreateLogger("testmod.floor")));

    /// <summary>The widget the mod's own pack writes last, which is the bar of the mod's own kind.</summary>
    private int TheBar()
    {
        var body = _tree.ChildOf(WidgetTree.Root, 0);
        return _tree.ChildOf(body, _tree.ChildCountOf(body) - 1);
    }

    // The mod's committed pack, opened through PackSet.Open and loaded with the mod's own def-type module
    // beside the engine's, exactly as a game loads a player's code mod. Its theme travels in the same pack,
    // so the theme library's own stage is attached to the load as a game attaches it.
    private ContentLoad Load(ScreenLibrary screens)
    {
        using var opened = PackSet.Open(
            [Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-mod-screens")]);
        return ContentLoad.Of(
            opened, DefTypes(), new RuleValueCatalogue([]), _themes.Load, screens.Load);
    }

    private static ContentLoad Written(ScreenLibrary screens, TestFolder folder, string defs)
    {
        using var opened = PackSet.Open([TestPacks.PackAt(folder, WrittenPack, null, (Defs, defs))]);
        return ContentLoad.Of(opened, DefTypes(), new RuleValueCatalogue([]), screens.Load);
    }

    private static DefTypeRegistry DefTypes() =>
        ModuleDefTypes.Of(new EngineScreenDefsModule(), new ScreenModule());

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => $"{fault.Where}: {fault.Message}"));
}
