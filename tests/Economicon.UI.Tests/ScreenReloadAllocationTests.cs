// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What building a screen again costs the frames it is built across (work/m5-mod-dev-mode/goal.md,
/// <i>Performance</i>): a frame asks whether a tree built again is waiting and draws on, and neither that
/// question nor the frames the build runs under may touch the heap. The build itself runs off the frame
/// thread, where the widgets and their state are made, and is not measured here.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ScreenReloadAllocationTests
{
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;
    private const int PixelSize = 6;

    private static readonly NamespacedId Plain = new(SwitchScene.Plain);
    private static readonly NamespacedId Panel = new("testpack.themes:panel");

    private SwitchScene _scene = null!;
    private WidgetTree _tree = null!;
    private IFontFace _face = null!;
    private ScreenReload _reload = null!;
    private Action? _held;

    [SetUp]
    public void SetUp()
    {
        _scene = new SwitchScene(
            ReloadDefs.ThemesColoured(new Rgba(16, 24, 32, 255)),
            SwitchDefs.Texts,
            SwitchDefs.Fonts(),
            screenDefs: ReloadDefs.ScreensSaying("kept"));
        _scene.Switching.Begin(_scene.Content.Switching(Plain, "en"), UiScale.One);
        _scene.WaitForTheLoad();
        Assert.That(_scene.FramesUntilItSwitches(60), Is.GreaterThan(0), "the first look is in use");

        _face = new FixedAdvanceFontFace();
        _tree = new WidgetTree(_scene.Screens.Kinds);
        _tree.Restyle(_scene.Switching.InUse!.Theme);
        _scene.Screens.Open(_tree, Panel, _face, PixelSize);
        _tree.LayOut(80, 80);

        // The build is held rather than run, so it stays under way for as long as the measurement needs.
        _reload = new ScreenReload(_scene.Screens, Panel, work => _held = work);
    }

    [TearDown]
    public void TearDown()
    {
        _held?.Invoke();
        _scene.Dispose();
    }

    [Test]
    public void FrameAfterFrameWithNoLayoutBuiltAgain_AllocatesNothing()
    {
        var onView = _tree;

        var allocated = Allocation.Measure(
            WarmUpFrames, MeasuredFrames, _ => onView = _reload.PutOnViewWhatWasBuilt() ?? onView);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(onView, Is.SameAs(_tree), "and no frame was handed another tree");
            Assert.That(_reload.Reloads, Is.Zero);
        });
    }

    [Test]
    public void FrameAfterFrameWhileTheScreenIsBeingBuiltAgain_AllocatesNothing()
    {
        Assert.That(_reload.Begin(_tree, _face, PixelSize), Is.True, "the build started");

        var onView = _tree;

        var allocated = Allocation.Measure(
            WarmUpFrames, MeasuredFrames, _ => onView = _reload.PutOnViewWhatWasBuilt() ?? onView);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(onView, Is.SameAs(_tree), "no frame was handed another tree");
            Assert.That(_reload.IsBuilding, Is.True, "and the build was still under way throughout");
            Assert.That(_reload.Reloads, Is.Zero);
        });
    }
}
