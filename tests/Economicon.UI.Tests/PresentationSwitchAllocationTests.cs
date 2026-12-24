// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a switch costs the frames it runs over (goal work/m5-themes-text, *Performance*): a warming frame
/// walks the glyphs the new set needs and asks the supply for what is missing, and a frame with no switch
/// under way does nothing at all. Neither may touch the heap. The load and the list it builds run off the
/// frame thread and are not measured here.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class PresentationSwitchAllocationTests
{
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    /// <summary>More frames than the measurement takes, so the warming never reaches its bound and swaps.</summary>
    private const int FramesAWarmingMayTake = 1_000_000;

    private SwitchScene _scene = null!;

    [SetUp]
    public void SetUp() => _scene = new SwitchScene(
        SwitchDefs.Themes,
        SwitchDefs.Texts,
        SwitchDefs.Fonts(),
        mostFramesAWarmingTakes: FramesAWarmingMayTake);

    [TearDown]
    public void TearDown() => _scene.Dispose();

    [Test]
    public void Advance_FrameAfterFrameOfWarming_AllocatesNothing()
    {
        // Nothing rasterizes in these frames, so every glyph of the set stays missing and every frame warms
        // again: the walk, the face's answer and the ask are what is measured.
        _scene.Switching.Begin(
            _scene.Content.Switching(new NamespacedId(SwitchScene.Plain), "en"), UiScale.One);
        _scene.WaitForTheLoad();

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => WarmOneFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_scene.Switching.State, Is.EqualTo(SwitchState.Warming), "it warmed all the way");
            Assert.That(_scene.Switching.GlyphsToWarm, Is.EqualTo(3));
        });
    }

    [Test]
    public void Advance_FrameAfterFrameWithNoSwitchUnderWay_AllocatesNothing()
    {
        var switched = true;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => switched = _scene.Switching.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(switched, Is.False);
        });
    }

    private void WarmOneFrame()
    {
        _scene.Glyphs.StartFrame();
        _scene.Switching.Advance();
    }
}
