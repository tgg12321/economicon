// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a widget the screen shows only while a reading says so costs a frame: nothing. The reading is read
/// in the same refresh every bound value is read in, and a reading that stood still shows and hides nothing,
/// so a screen holding one of these pays the same zero bytes a screen without one does
/// (.claude/rules/performance.md).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class WidgetShownWhileAllocationTests
{
    private const int PixelSize = 11;

    private const int WarmUpFrames = 20;

    private const int MeasuredFrames = 2_000;

    private const int AreaWidth = 640;

    private const int AreaHeight = 480;

    private const string Screen = "testpack.screens:main";

    private const string View = ScreenPacks.View;

    // Three lines in a column, the middle one on the screen only while the reading says so, so a measured
    // frame that flips the reading places the column's children again.
    private const string AColumnWhoseMiddleLineComesAndGoes = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:body",
            "screen": "testpack.screens:main", "kind": "engine:column" },
          { "type": "engine:widget", "id": "testpack.screens:place",
            "screen": "testpack.screens:main", "kind": "engine:text",
            "holder": "testpack.screens:body", "text": "Rimehold", "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:warning",
            "screen": "testpack.screens:main", "kind": "engine:text",
            "holder": "testpack.screens:body", "text": "Freezing over",
            "shownWhile": "Freezing", "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:warm",
            "screen": "testpack.screens:main", "kind": "engine:button",
            "holder": "testpack.screens:body", "text": "Warm", "command": "warm",
            "height": { "pixels": 20 } }
        ]
        """;

    private TestFolder _folder = null!;
    private WarmthView _view = null!;
    private BoundValues<WarmthView> _bound = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestFolder.Create();
        _view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, _folder, AColumnWhoseMiddleLineComesAndGoes);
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
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void Frame_WarmedFramesWhoseReadingTakesAWidgetOnAndOffTheScreen_AllocateNothing()
    {
        var list = new UiDrawList(new DrawQuad[64], new DrawGlyphRun[16], new LaidOutGlyph[512]);
        var hidden = 0;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            run =>
            {
                _view.Freezing = run % 2 == 0;
                _bound.Refresh(-1);
                _tree.LayOut(AreaWidth, AreaHeight);
                list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
                _tree.WriteDrawList(list);
                hidden += _tree.IsShown(_tree.WidgetOf("testpack.screens:warning")) ? 0 : 1;
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(hidden, Is.GreaterThan(0), "the reading really took the widget off the screen");
        });
    }

    [Test]
    public void Frame_WarmedFramesWhoseReadingStandsStill_AllocateNothingAndLayOutNothing()
    {
        _view.Freezing = false;
        _bound.Refresh(-1);
        _tree.LayOut(AreaWidth, AreaHeight);
        var laidOut = -1;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            _ =>
            {
                _bound.Refresh(-1);
                _tree.LayOut(AreaWidth, AreaHeight);
                laidOut = _tree.WidgetsLaidOutAgain;
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(laidOut, Is.Zero, "a reading that said the same thing lays nothing out again");
        });
    }
}
