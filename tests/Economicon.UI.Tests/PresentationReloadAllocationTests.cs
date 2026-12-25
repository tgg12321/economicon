// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.HotReload;
using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What mod-development mode costs the frames of a game nobody is editing, and the frames a reload is read
/// over (work/m5-mod-dev-mode/goal.md, <i>Performance</i>): a frame takes whatever the watcher has settled,
/// starts the read that is waiting and moves the switch along, and none of that may touch the heap. The read
/// itself runs off the frame thread and is not measured here.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class PresentationReloadAllocationTests
{
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    /// <summary>More frames than the measurement takes, so the warming never reaches its bound and swaps.</summary>
    private const int FramesAWarmingMayTake = 1_000_000;

    private static readonly NamespacedId Plain = new(SwitchScene.Plain);

    private SwitchScene _scene = null!;
    private PresentationReload _reload = null!;
    private PackWatch _watch = null!;

    [SetUp]
    public void SetUp()
    {
        _scene = new SwitchScene(
            ReloadDefs.ThemesColoured(new Rgba(16, 24, 32, 255)),
            SwitchDefs.Texts,
            SwitchDefs.Fonts(),
            mostFramesAWarmingTakes: FramesAWarmingMayTake);
        _reload = _scene.Reloading();
        _watch = PackWatch.Over(SwitchScene.Pack, _scene.PackFolder, TimeProvider.System);
    }

    [TearDown]
    public void TearDown()
    {
        _watch.Dispose();
        _scene.Dispose();
    }

    [Test]
    public void FrameAfterFrameWithTheWatcherRunningAndNothingSaved_AllocatesNothing()
    {
        var began = true;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => began = OneFrameOfTheMode());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(began, Is.False, "there was nothing to read");
            Assert.That(_reload.Reads, Is.Zero);
        });
    }

    [Test]
    public void FrameAfterFrameWhileAReloadIsBeingWarmedIn_AllocatesNothing()
    {
        // Nothing rasterizes in these frames, so every glyph of the reloaded set stays missing and every
        // frame warms again: this measures the frames between a save being read and the look being swapped.
        _reload.SomethingWasSaved();
        Assert.That(_reload.BeginWhatIsDue(Plain, "en", UiScale.One), Is.True);
        _scene.WaitForTheLoad();
        Assert.That(_scene.Switching.State, Is.EqualTo(SwitchState.Warming), "the read finished and found no fault");

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => OneFrameOfTheMode());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_scene.Switching.State, Is.EqualTo(SwitchState.Warming), "it warmed all the way");
        });
    }

    // One frame of a game in mod-development mode: take what the watcher settled, start the read it is
    // waiting for, warm the switch under way and take whatever the read that finished left for the tools to
    // show. Answers whether this frame started a read.
    private bool OneFrameOfTheMode()
    {
        while (_watch.TryTakeEdit(out _))
        {
            _reload.SomethingWasSaved();
        }

        var began = _reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        _scene.Glyphs.StartFrame();
        _scene.Switching.Advance();
        _reload.TakeWhatTheReadLeft();
        return began;
    }
}
