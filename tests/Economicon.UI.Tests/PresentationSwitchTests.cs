// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Switching the look and the wording of a running interface (goal work/m5-themes-text, T6): the load and its
/// checks run off the frame thread, the old set stays on screen until the new one's glyphs are all there, and
/// then one frame puts the whole new set in use. A load that reported a fault changes nothing.
/// </summary>
public class PresentationSwitchTests
{
    private const int MostFrames = 60;

    [Test]
    public void Begin_TheLoadOfANewLookAndWording_RunsItOffTheFrameThread()
    {
        using var scene = Scene();
        var ranOn = 0;
        var load = scene.Content.Switching(new NamespacedId(SwitchScene.Plain), "en");

        scene.Switching.Begin(
            faults =>
            {
                ranOn = Environment.CurrentManagedThreadId;
                return load(faults);
            },
            UiScale.One);
        scene.WaitForTheLoad();

        Assert.Multiple(() =>
        {
            Assert.That(ranOn, Is.Not.Zero, "the load ran");
            Assert.That(
                ranOn,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "and not on the thread that draws the frames");
            Assert.That(scene.Switching.State, Is.EqualTo(SwitchState.Warming));
            Assert.That(scene.Switching.GlyphsToWarm, Is.EqualTo(3), "a, b and c at the one size styled");
            Assert.That(scene.Switching.InUse, Is.Null, "nothing is in use until its glyphs are there");
        });
    }

    [Test]
    public void Advance_WhileTheLoadIsStillRunning_PutsNothingInUse()
    {
        using var scene = Scene();
        var started = new ManualResetEventSlim();
        var goOn = new ManualResetEventSlim();
        var load = scene.Content.Switching(new NamespacedId(SwitchScene.Plain), "en");
        scene.Switching.Begin(
            faults =>
            {
                started.Set();
                goOn.Wait(TimeSpan.FromSeconds(10));
                return load(faults);
            },
            UiScale.One);
        started.Wait(TimeSpan.FromSeconds(10));

        var switched = scene.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(switched, Is.False);
            Assert.That(scene.Switching.State, Is.EqualTo(SwitchState.Loading));
            Assert.That(scene.Switching.FramesTaken, Is.EqualTo(1), "the frame is counted all the same");
            Assert.That(scene.Switching.InUse, Is.Null);
        });

        goOn.Set();
        scene.WaitForTheLoad();
    }

    [Test]
    public void Advance_WhenTheNewSetsGlyphsAreAllThere_PutsTheWholeSetInUseInOneFrame()
    {
        using var scene = Scene();
        SwitchTo(scene, SwitchScene.Plain, "en");
        var wasInUse = scene.Switching.InUse;

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchScene.Dark), "xx"), UiScale.One);
        scene.WaitForTheLoad();
        var frames = SwitchesAfterKeeping(scene, wasInUse);

        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.GreaterThan(1), "a frame drew the old set while the new one warmed");
            Assert.That(scene.Switching.InUse!.Theme.Theme.ToString(), Is.EqualTo(SwitchScene.Dark));
            Assert.That(scene.Switching.InUse!.Language, Is.EqualTo("xx"));
            Assert.That(scene.Texts.Language, Is.EqualTo("xx"), "the wording changed with the look");
            Assert.That(scene.Switching.State, Is.EqualTo(SwitchState.Settled));
        });
    }

    [Test]
    public void Advance_ALoadThatReportedAFault_LeavesTheLookAndWordingInUseAndSaysWhy()
    {
        using var scene = Scene();
        SwitchTo(scene, SwitchScene.Plain, "en");
        var wasInUse = scene.Switching.InUse;

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchDefs.Broken), "xx"), UiScale.One);
        scene.WaitForTheLoad();
        var switched = scene.Frame();

        var fault = scene.Switching.Faults.Single();
        Assert.Multiple(() =>
        {
            Assert.That(switched, Is.False);
            Assert.That(scene.Switching.State, Is.EqualTo(SwitchState.Refused));
            Assert.That(scene.Switching.InUse, Is.SameAs(wasInUse), "the old set is still the one in use");
            Assert.That(scene.Texts.Language, Is.EqualTo("en"), "and the old wording with it");
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingReference));
            Assert.That(fault.Where.Pack, Is.EqualTo(SwitchScene.Pack));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/themes.json"));
            Assert.That(fault.Where.Line, Is.GreaterThan(0));
        });
    }

    [Test]
    public void FramesTaken_AfterASwitch_IsHowManyFramesItTook()
    {
        using var scene = Scene();
        SwitchTo(scene, SwitchScene.Plain, "en");

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchScene.Dark), "xx"), UiScale.One);
        scene.WaitForTheLoad();
        var frames = scene.FramesUntilItSwitches(MostFrames);

        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.GreaterThan(1), "the glyphs took a frame of their own to arrive");
            Assert.That(scene.Switching.FramesTaken, Is.EqualTo(frames));
            Assert.That(scene.Switching.GlyphsWarmed, Is.EqualTo(scene.Switching.GlyphsToWarm));
            Assert.That(scene.Switching.Refills, Is.Zero, "nothing on screen was thrown out for it");
        });
    }

    [Test]
    public void Begin_WhileASwitchIsUnderWay_IsRefused()
    {
        using var scene = Scene();
        var load = scene.Content.Switching(new NamespacedId(SwitchScene.Plain), "en");
        scene.Switching.Begin(load, UiScale.One);
        scene.WaitForTheLoad();

        Assert.That(
            () => scene.Switching.Begin(load, UiScale.One),
            Throws.InvalidOperationException.With.Message.Contains("under way already"));
    }

    [Test]
    public void Advance_AfterALoadThatThrew_ThrowsItOnTheFrameThread()
    {
        using var scene = Scene();

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId("testpack.themes:no-such-theme"), "en"), UiScale.One);
        scene.WaitForTheLoad();

        Assert.That(
            () => scene.Frame(),
            Throws.ArgumentException.With.Message.Contains("no-such-theme"));
    }

    [Test]
    public void Begin_ALanguageNoPackDeclares_ThrowsOnTheFrameThreadAndChangesNothing()
    {
        using var scene = Scene();
        SwitchTo(scene, SwitchScene.Plain, "en");

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchScene.Dark), "zz"), UiScale.One);
        scene.WaitForTheLoad();

        Assert.Multiple(() =>
        {
            Assert.That(() => scene.Frame(), Throws.ArgumentException.With.Message.Contains("'zz'"));
            Assert.That(scene.Texts.Language, Is.EqualTo("en"));
        });
    }

    [Test]
    public void Begin_AfterALoadThatThrew_StartsOverAndSwitches()
    {
        using var scene = Scene();
        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId("testpack.themes:no-such-theme"), "en"), UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(() => scene.Frame(), Throws.ArgumentException);

        SwitchTo(scene, SwitchScene.Plain, "en");

        Assert.Multiple(() =>
        {
            Assert.That(scene.Switching.InUse!.Theme.Theme.ToString(), Is.EqualTo(SwitchScene.Plain));
            Assert.That(scene.Switching.State, Is.EqualTo(SwitchState.Settled), "and the throw is not thrown again");
        });
    }

    [Test]
    public void Begin_AfterALoadThatThrewWithNoFrameInBetween_ThrowsNothingOutOfTheNewSwitch()
    {
        // The host loop reaches this: the frame that sees the refusal begins the next switch itself, so the
        // throw of the load that was refused must not be waiting for that switch's first frame.
        using var scene = Scene();
        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId("testpack.themes:no-such-theme"), "en"), UiScale.One);
        scene.WaitForTheLoad();

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchScene.Plain), "en"), UiScale.One);
        scene.WaitForTheLoad();
        var frames = scene.FramesUntilItSwitches(MostFrames);

        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.GreaterThan(0), "the good switch finished, throwing nothing");
            Assert.That(scene.Switching.InUse!.Theme.Theme.ToString(), Is.EqualTo(SwitchScene.Plain));
        });
    }

    private static SwitchScene Scene() =>
        new(SwitchDefs.Themes, SwitchDefs.Texts, SwitchDefs.Fonts(), mostFramesAWarmingTakes: MostFrames);

    // The first switch of a scene, so a later one has a look and a wording to replace.
    private static void SwitchTo(SwitchScene scene, string theme, string language)
    {
        scene.Switching.Begin(scene.Content.Switching(new NamespacedId(theme), language), UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(
            scene.FramesUntilItSwitches(MostFrames),
            Is.GreaterThan(0),
            FormattableString.Invariant($"the switch to {theme} and {language} finished"));
    }

    // Drives frames until the switch swaps, checking that every frame before it still draws the old set.
    private static int SwitchesAfterKeeping(SwitchScene scene, PresentationSet? old)
    {
        for (var frame = 1; frame <= MostFrames; frame++)
        {
            if (scene.Frame())
            {
                return frame;
            }

            Assert.That(scene.Switching.InUse, Is.SameAs(old), "the old look and wording stay on screen");
        }

        Assert.Fail("the switch never finished.");
        return 0;
    }
}
