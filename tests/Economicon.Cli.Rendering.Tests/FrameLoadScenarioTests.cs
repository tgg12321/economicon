// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Presentation;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The combined frame: the sample's own scene, drawn from what its session published through the host,
/// with 100,000 moving sprites, 10,000 changing mesh instances and 20,000 glyphs in the same frame
/// (work/m4-frame-bench/goal.md, <c>frame-load</c>). Each test owns SDL and the allocation counter for the
/// life of its pass.
/// </summary>
[NonParallelizable]
public class FrameLoadScenarioTests
{
    // A frame the size of a quarter of the acceptance target on each side, which the mesh field lays out
    // exactly, with a hundredth of the sprites: the composition is the same at any size, and a check that
    // drives frames by hand wants a frame of microseconds rather than milliseconds.
    private const int SmallWidth = 640;
    private const int SmallHeight = 360;
    private const int SmallSprites = 1_000;

    // Frames enough that the session has published several ticks of its own and the tick a frame draws has
    // moved on, and few enough that driving them by hand costs the test a fraction of a second.
    private const int FramesDrivenByHand = FrameLoad.Warmup + 256;

    /// <summary>
    /// One measured pass, run the way the bench verb runs it: every measured frame drew the sample's figures,
    /// the sprite field, the mesh instances and the glyphs together, nothing was skipped for want of a
    /// buffer, and a frame allocated nothing. The pass judges its own counts, so a frame that drew part of
    /// the scene, waited or lost its publication fails here through <c>Faults</c>.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoadGpu_OnePass_DrawsTheSampleAndAllThreeLoadsInEveryFrame()
    {
        using var suite = new PresentationSuite();
        var scenario = suite.Scenarios().Single(
            one => string.Equals(one.Name, PresentationSuite.FrameLoadName, StringComparison.Ordinal));

        var measurement = ScenarioMeasurement.Of(scenario, TimeProvider.System);

        Assert.That(scenario.Faults!(), Is.Empty);
        Assert.That(measurement.AllocatedBytes, Is.Zero);
        using var json = JsonDocument.Parse(scenario.LastTickJson!());
        var report = json.RootElement;
        var drawn = report.GetProperty("everyMeasuredFrameDrew");
        var buffers = report.GetProperty("buffers");
        Assert.Multiple(() =>
        {
            // The whole inventory in one frame, counted off the frame's own report and not summed from
            // separate passes: the field's sprites, the sample's figures and the mesh's horizon line in the
            // scene pass, the brackets over them, and every glyph of the readouts in the interface pass.
            Assert.That(report.GetProperty("variant").GetString(), Is.EqualTo("base"));
            Assert.That(report.GetProperty("targetWidth").GetInt32(), Is.EqualTo(FrameLoad.SceneWidth));
            Assert.That(report.GetProperty("targetHeight").GetInt32(), Is.EqualTo(FrameLoad.SceneHeight));
            Assert.That(drawn.GetProperty("movingSprites").GetInt32(), Is.EqualTo(FrameLoad.SceneSprites));
            Assert.That(drawn.GetProperty("figures").GetInt32(), Is.EqualTo(SampleSceneModule.DefaultFigures));
            Assert.That(drawn.GetProperty("meshInstances").GetInt32(), Is.EqualTo(FrameLoad.MeshInstancesAFrame));
            Assert.That(drawn.GetProperty("glyphs").GetInt32(), Is.EqualTo(TextScreen.Glyphs));
            Assert.That(
                drawn.GetProperty("scenePassSprites").GetInt32(),
                Is.EqualTo(FrameLoad.SceneSprites + SampleSceneModule.DefaultFigures
                    + MeshField.SpritesInTheScenePass));
            Assert.That(
                drawn.GetProperty("overlayPassSprites").GetInt32(),
                Is.EqualTo(MeshField.SpritesAFrame - MeshField.SpritesInTheScenePass));
            Assert.That(
                drawn.GetProperty("uiPassSprites").GetInt32(), Is.GreaterThan(TextScreen.Glyphs));
            Assert.That(drawn.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
            Assert.That(drawn.GetProperty("meshInstancesSkipped").GetInt32(), Is.Zero);
            Assert.That(drawn.GetProperty("framesShortOfTheWholeScene").GetInt32(), Is.Zero);

            // The window: at least the frames the acceptance asks for, every one of them showing a published
            // tick the session moved on through, and none of them waiting.
            Assert.That(
                report.GetProperty("measuredFrames").GetInt32(),
                Is.GreaterThanOrEqualTo(FrameLoad.Measured));
            Assert.That(report.GetProperty("framesWithNoPublicationTick").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("frameWaits").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("publicationWaits").GetInt64(), Is.Zero);
            Assert.That(
                report.GetProperty("lastShownTick").GetInt64(),
                Is.GreaterThan(report.GetProperty("firstShownTick").GetInt64()));

            // The buffers the combined scene was given, named in the report so the run says what it reserved
            // and not only what it drew (goal.md, frame-load).
            Assert.That(
                buffers.GetProperty("spritesAFrame").GetInt32(),
                Is.EqualTo(FrameLoad.SceneSprites + SampleSceneModule.DefaultFigures + MeshField.SpritesAFrame
                    + TextScreen.Glyphs + SceneView.MostTickCharacters + SceneView.MostMarkers));
            Assert.That(
                buffers.GetProperty("meshInstancesAFrame").GetInt32(),
                Is.EqualTo(FrameLoad.MeshInstancesAFrame));
            Assert.That(buffers.GetProperty("publicationRows").GetInt32(),
                Is.EqualTo(SampleSceneModule.DefaultFigures));
        });

        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{PresentationSuite.FrameLoadName}: {report.GetProperty("measuredFrames").GetInt32()} measured frames, median {measurement.MedianNanoseconds / 1e6:F4} ms, p99 {measurement.Percentile99Nanoseconds / 1e6:F4} ms, maximum {measurement.MaximumNanoseconds / 1e6:F4} ms, {measurement.Hitches} hitches"));
    }

    /// <summary>
    /// The views draw what the session completed and published: while the world runs, the publication tick
    /// the frames draw moves on with it, every frame draws one, and no publication read waits. A static
    /// fixture beside a running world draws the same tick for ever and fails this.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoad_WhileTheWorldRuns_DrawsAPublicationThatMovesOn()
    {
        using var load = SmallFrameLoad(modded: false);
        var run = load.Start(TimeProvider.System);
        var first = load.LastShownTick;

        DriveFrames(run, FramesDrivenByHand);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.GreaterThanOrEqualTo(0));
            Assert.That(load.LastShownTick, Is.GreaterThan(first));
            Assert.That(load.FramesWithNoPublicationTick, Is.Zero);
            Assert.That(load.PublicationWaits, Is.Zero);
            Assert.That(load.FrameWaits, Is.Zero);
        });
    }

    /// <summary>
    /// And it is the publication the frames follow and not their own count: with the session paused, the
    /// frames go on drawing and the tick they draw does not move, which is what makes the test above a
    /// proof about published values rather than about elapsed frames.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoad_WithTheSessionPaused_KeepsDrawingTheTickItLastPublished()
    {
        using var load = SmallFrameLoad(modded: false);
        var run = load.Start(TimeProvider.System);

        load.PauseTheSession();
        DriveFrames(run, FrameLoad.Warmup);
        var paused = load.LastShownTick;
        DriveFrames(run, FramesDrivenByHand);

        Assert.Multiple(() =>
        {
            Assert.That(paused, Is.GreaterThanOrEqualTo(0));
            Assert.That(load.LastShownTick, Is.EqualTo(paused));
            Assert.That(load.MeasuredFrames, Is.Positive);
            Assert.That(load.FramesWithNoPublicationTick, Is.Zero);
        });
    }

    /// <summary>
    /// Both of the sample's startup variants compose the same scene and each says in its report which one it
    /// was: the base packs alone, and the data mod over them. The mod's own replacements and the sample's
    /// per-machine pictures stay the sample's own proofs; what this checks is that the composition runs
    /// either way (goal.md, <c>frame-load</c>).
    /// </summary>
    [Test]
    [Category("Slow")]
    [TestCase(false, "base")]
    [TestCase(true, "data-mod")]
    public void FrameLoad_InEitherStartupVariant_DrawsTheWholeSceneAndNamesTheVariant(
        bool modded, string variant)
    {
        using var load = SmallFrameLoad(modded);
        var run = load.Start(TimeProvider.System);

        DriveFrames(run, FramesDrivenByHand);

        using var json = JsonDocument.Parse(load.Report());
        var report = json.RootElement;
        var drawn = report.GetProperty("everyMeasuredFrameDrew");
        Assert.Multiple(() =>
        {
            Assert.That(load.Faults(), Is.Empty);
            Assert.That(report.GetProperty("variant").GetString(), Is.EqualTo(variant));
            Assert.That(
                report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Is.EqualTo(SamplePacks.LoadOrderFor(modded)));
            Assert.That(drawn.GetProperty("movingSprites").GetInt32(), Is.EqualTo(SmallSprites));
            Assert.That(drawn.GetProperty("figures").GetInt32(), Is.EqualTo(SampleSceneModule.DefaultFigures));
            Assert.That(drawn.GetProperty("glyphs").GetInt32(), Is.EqualTo(TextScreen.Glyphs));
        });
    }

    /// <summary>
    /// A frame too small to hold the whole scene fails the run rather than quietly drawing less of it: given
    /// one sprite fewer than the composition always draws, the renderer refuses sprites and the run ends
    /// naming them instead of measuring a shorter scene (goal.md, <c>frame-load</c>, the caller-owned
    /// buffers). The buffer the scene is really given keeps room for the longest tick and both markers
    /// besides, which is why this one is cut to the content every frame holds.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoad_WithASpriteBufferShortOfTheScene_FailsTheRunInsteadOfDrawingLess()
    {
        var buffers = FrameLoadBuffers.For(SmallSprites, SmallWidth, SmallHeight);
        using var load = new FrameLoad(
            modded: false, SmallSprites, SmallWidth, SmallHeight,
            buffers with
            {
                SpritesAFrame = SmallSprites + SampleSceneModule.DefaultFigures + MeshField.SpritesAFrame
                    + TextScreen.Glyphs - 1,
            });

        Assert.That(
            () => load.Start(TimeProvider.System),
            Throws.InvalidOperationException.With.Message.Contains("sprites"));
    }

    private static FrameLoad SmallFrameLoad(bool modded) =>
        new(modded, SmallSprites, SmallWidth, SmallHeight,
            FrameLoadBuffers.For(SmallSprites, SmallWidth, SmallHeight));

    // Frames driven by hand rather than measured: what these tests read is what the session and the views did
    // while they were drawn, not how long any of them took.
    private static void DriveFrames(Action<long> run, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            run(frame);
        }
    }
}
