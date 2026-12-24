// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a screen built from a pack costs on the frame path (goal work/m5-layout-files, T2). Reading the file
/// and binding its names happen once, as the screen is built; every frame afterwards is the same refresh and
/// the same click a screen written in code pays, so a screen a modder wrote may not cost a frame anything a
/// hand-written one does not.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ScreenBindingAllocationTests
{
    private const int PixelSize = 11;

    private const int WarmUpFrames = 20;

    private const int MeasuredFrames = 2_000;

    private const int AreaWidth = 640;

    private const int AreaHeight = 480;

    private const string Screen = "testpack.screens:main";

    private const string View = "testpack.screens:warmth";

    private static readonly string[] Places = ["Rimehold", "Stonewater"];

    private const string ABoundScreen = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:place",
            "screen": "testpack.screens:main", "kind": "engine:text", "binding": "Place",
            "width": { "pixels": 160 }, "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:freezing",
            "screen": "testpack.screens:main", "kind": "engine:checkbox",
            "text": "Freezing", "binding": "Freezing",
            "width": { "pixels": 160 }, "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:warm",
            "screen": "testpack.screens:main", "kind": "engine:button",
            "text": "Warm", "command": "warm",
            "width": { "pixels": 80 }, "height": { "pixels": 24 } }
        ]
        """;

    private TestFolder _folder = null!;
    private WarmthView _view = null!;
    private BoundValues<WarmthView> _bound = null!;
    private WidgetTree _tree = null!;
    private int _button;

    [SetUp]
    public void SetUp()
    {
        _folder = TestFolder.Create();
        _view = new WarmthView();
        var views = new ViewModelTypes();
        views.Register(
            new NamespacedId("testpack.screens:screens"), ViewModelType.Of<WarmthView>(new NamespacedId(View)));
        var screens = new ScreenLibrary(new WidgetTypes(), views);
        var load = ScreenPacks.Written(screens, _folder, ABoundScreen);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.Message)));
        _bound = new BoundValues<WarmthView>(_view);
        _tree = new WidgetTree();
        screens.Open(
            _tree,
            new NamespacedId(Screen),
            new FixedAdvanceFontFace(),
            PixelSize,
            ScreenBindings.Of(
                ViewModelType.Of<WarmthView>(new NamespacedId(View)),
                _bound,
                text: _view.Text,
                truth: _view.Truth,
                gives: _view.Give));
        _button = _tree.ChildOf(WidgetTree.Root, 2);
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void Refresh_FramesInWhichEveryBoundPropertyOfAPackScreenMoved_AllocatesNothing()
    {
        var written = -1;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            run =>
            {
                // Strings the test holds, as a view model filled from a publication holds its own: a binding
                // hands the widget the string itself and never builds one.
                _view.Place = Places[run % Places.Length];
                _view.Freezing = run % 2 == 0;
                written = _bound.Refresh();
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.EqualTo(2), "both widgets the file bound were written into");
        });
    }

    [Test]
    public void Refresh_FramesInWhichNoBoundPropertyOfAPackScreenMoved_AllocatesNothing()
    {
        _view.Place = "Rimehold";
        var written = -1;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => written = _bound.Refresh());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.Zero, "a frame in which nothing moved writes into no widget");
        });
    }

    /// <summary>
    /// The frame path of an open screen: laying it out and writing its draw list, which is what every frame
    /// of a screen on view does whether a pack or code built it (goal.md, <i>Performance</i>). The opening
    /// itself allocates - the defs, the widget state and the tree's arrays - and happens once.
    /// </summary>
    [Test]
    public void Frame_WarmedFramesOfAnOpenPackScreen_AllocateNothing()
    {
        var list = new UiDrawList(new DrawQuad[64], new DrawGlyphRun[16], new LaidOutGlyph[512]);
        var quads = 0;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            _ =>
            {
                _tree.LayOut(AreaWidth, AreaHeight);
                list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
                _tree.WriteDrawList(list, WidgetLooks.Neutral);
                quads = list.Quads.Length;
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_tree.Screen, Is.EqualTo(new NamespacedId(Screen)), "the screen stayed open");
            Assert.That(quads, Is.GreaterThan(0), "every measured frame drew the screen");
        });
    }

    [Test]
    public void Clicked_FramesInWhichThePackScreensButtonIsClicked_AllocatesNothing()
    {
        var given = false;

        var allocated = Allocation.Measure(
            WarmUpFrames, MeasuredFrames, _ => given = _bound.Clicked(_tree, _button));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(given, Is.True, "every measured frame gave the command the file named");
            Assert.That(_view.Warmth, Is.EqualTo(WarmUpFrames + MeasuredFrames));
        });
    }
}
