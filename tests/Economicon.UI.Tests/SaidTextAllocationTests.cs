// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a widget's said text costs on the frame path (goal work/m5-themes-text, <i>Performance</i>): a frame
/// refreshes every binding and lays out whatever a published value changed, so neither filling a wording
/// from a view model nor laying the filled characters out again may touch the heap.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class SaidTextAllocationTests
{
    private const int PixelSize = 2;
    private const int ScreenWidth = 200;
    private const int ScreenHeight = 60;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    private TestFolder _folder = null!;
    private JsonLinesLog _log = null!;
    private TextLibrary _texts = null!;
    private WarmthView _view = null!;
    private BoundValues<WarmthView> _bound = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestFolder.Create();
        _log = TextPacks.Log();
        _texts = TextPacks.Library(_log);
        var load = TextPacks.Written(_texts, _folder, Wordings.Defs);
        Assert.That(load.Errors, Is.Empty);
        _view = new WarmthView();
        _bound = new BoundValues<WarmthView>(_view);
        _tree = new WidgetTree();
        var label = new TextWidget("", new FixedAdvanceFontFace(), PixelSize);
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Text), new WidgetLayout { Grow = 1 }, label);
        _bound.Says(label, _texts, new NamespacedId("testpack.themes:warmth"));
        _bound.Fills(label, "Warmth", _view.Whole);
    }

    [TearDown]
    public void TearDown()
    {
        _log.Dispose();
        _folder.Dispose();
    }

    [Test]
    public void Refresh_FramesInWhichAFilledNumberMovedAfterWarmUp_AllocatesNothing()
    {
        var written = -1;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            run =>
            {
                // Two digits in every frame: a number that gained one would grow the widget's buffer, which
                // is what text getting longer costs once and not what a frame costs.
                _view.Warmth = 10 + (run % 90);
                written = _bound.Refresh(tick: 0);
                _tree.LayOut(ScreenWidth, ScreenHeight);
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.EqualTo(1), "every measured frame filled the text and wrote it in");
        });
    }

    [Test]
    public void Refresh_FramesInWhichNoFilledValueMovedAfterWarmUp_AllocatesNothing()
    {
        _view.Warmth = 7;
        var written = -1;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            _ =>
            {
                written = _bound.Refresh(tick: 0);
                _tree.LayOut(ScreenWidth, ScreenHeight);
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.Zero, "a frame in which nothing was published fills no text again");
        });
    }
}
