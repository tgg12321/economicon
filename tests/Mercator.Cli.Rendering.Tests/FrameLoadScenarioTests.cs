// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Mercator.Core;
using Mercator.Testing;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Presentation;

namespace Mercator.Cli.Rendering.Tests;

/// <summary>
/// The combined frame: the sample's own scene, drawn from what its session published through the host,
/// with 100,000 moving sprites, 10,000 changing mesh instances and 20,000 glyphs in the same frame
/// (work/m4-frame-bench/goal.md, <c>frame-load</c>). Each test owns SDL and the allocation counter for the
/// life of its pass.
/// </summary>
// The frames here are driven by hand and counted in dozens, never in thousands: one full-size frame of this
// scene takes seconds on a CI machine with no GPU, where a whole measured pass would take hours, and the
// numbers of a measured pass are the owner's acceptance run rather than the gate's
// (work/m4-frame-bench/progress.md, T3; main's own 00450773 for the two rows before this one).
[NonParallelizable]
public class FrameLoadScenarioTests
{
    // A frame the size of a quarter of the acceptance target on each side, which the mesh field lays out
    // exactly, with a hundredth of the sprites: the composition is the same at any size, and a check that
    // drives frames by hand wants a frame of microseconds rather than milliseconds.
    private const int SmallWidth = 640;
    private const int SmallHeight = 360;
    private const int SmallSprites = 1_000;

    // The warm-up a hand-driven check asks for instead of the pass's own 512: what these tests read is what
    // a measured frame drew, and the pass observes nothing before its warm-up is over.
    private const int WarmupDrivenByHand = 2;

    // Measured frames enough that every pass of the frame has drawn the whole scene several times over.
    private const int MeasuredFramesDrivenByHand = 8;

    // The warm-up the allocation check gives the frame instead: something of SDL's or the runtime's is paid
    // once over a frame's first dozens (the pass itself warms up over 512 for the same reason), and a byte
    // paid once is not a byte a frame allocates.
    private const int WarmupBeforeCountingBytes = 64;

    // How long a check draws frames waiting for something another thread does: a publication, a hundred
    // textures of 4 MiB each, a refill's glyphs. A span of time and not a count of frames, because on a
    // machine that draws in software those threads get fewer turns a frame; it only stops a wait that never
    // ends.
    private static readonly TimeSpan GiveUpWaitingAfter = TimeSpan.FromMinutes(20);

    // The textures the measured frames load, generated once for the whole fixture: the acceptance's own
    // workload, which every check here draws under (EngineSuite.ArtLoad).
    private GeneratedArt _art = null!;

    [OneTimeSetUp]
    public void GenerateTheArt() =>
        _art = new GeneratedArt(EngineSuite.ArtLoadTextures, EngineSuite.ArtLoadTextureSide);

    [OneTimeTearDown]
    public void DisposeTheArt() => _art.Dispose();

    /// <summary>
    /// The acceptance's own scene, offscreen at 2560 by 1440: every measured frame drew the sample's figures,
    /// the 100,000 sprites, the 10,000 mesh instances and the 20,000 glyphs together, none of it was skipped
    /// for want of a buffer, and the frame's own report says so rather than the sum of separate passes. How
    /// long a measured pass of it takes is the owner's acceptance run (goal.md, <c>Acceptance</c>).
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoadGpu_AtTheAcceptancesSize_DrawsTheSampleAndAllThreeLoadsInEveryMeasuredFrame()
    {
        using var load = new FrameLoad(
            PresentationSuite.FrameLoadIsModded,
            FrameLoad.SceneSprites,
            FrameLoad.SceneWidth,
            FrameLoad.SceneHeight,
            FrameLoadBuffers.For(
                FrameLoad.SceneSprites, EngineSuite.ArtLoadTextures, FrameLoad.SceneWidth,
                FrameLoad.SceneHeight),
            _art)
        {
            WarmupFrames = WarmupDrivenByHand,
        };
        var run = load.Start(TimeProvider.System);

        // The resource work is asked for on the first measured frame, and the refill it starts empties the
        // atlas: until its glyphs are back the readouts' own counts are the refill's and not the screen's
        // (FrameLoad.Frames), so the frames here run on until a measured frame has drawn the whole atlas
        // again. How many frames that takes is the glyph thread's against a frame loop driven by hand, which a
        // busy or a hosted PC moves (progress.md, T18), so the bound only stops a refill that never ends.
        var frames = DriveFramesUntil(
            run,
            () => load.MeasuredFrames >= MeasuredFramesDrivenByHand
                && load.AMeasuredFrameHasSeenTheWholeAtlas,
            $"at least {MeasuredFramesDrivenByHand} measured frames and one that saw the whole atlas");

        using var json = JsonDocument.Parse(load.Report());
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
            Assert.That(
                report.GetProperty("measuredFrames").GetInt32(),
                Is.EqualTo(frames - WarmupDrivenByHand));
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
            // At least the readouts' own glyphs: the sample's tick number and its markers ride in the same
            // pass, and a frame that drew none of them still drew every glyph of the readouts.
            Assert.That(
                drawn.GetProperty("uiPassSprites").GetInt32(),
                Is.GreaterThanOrEqualTo(TextScreen.Glyphs));
            // The art is still arriving over these frames, so the sprites a frame skipped are its textures
            // and never the composition's: the scene-pass count above is the composition's alone.
            Assert.That(
                drawn.GetProperty("spritesSkipped").GetInt32(),
                Is.LessThanOrEqualTo(EngineSuite.ArtLoadTextures));
            Assert.That(drawn.GetProperty("meshInstancesSkipped").GetInt32(), Is.Zero);
            Assert.That(drawn.GetProperty("framesShortOfTheWholeScene").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("framesWithNoPublicationTick").GetInt32(), Is.Zero);

            // The buffers the combined scene was given, named in the report so the run says what it reserved
            // and not only what it drew (goal.md, frame-load).
            Assert.That(
                buffers.GetProperty("spritesAFrame").GetInt32(),
                Is.EqualTo(FrameLoad.SceneSprites + EngineSuite.ArtLoadTextures
                    + SampleSceneModule.DefaultFigures + MeshField.SpritesAFrame
                    + TextScreen.Glyphs + SceneView.MostTickCharacters + SceneView.MostMarkers));
            Assert.That(
                buffers.GetProperty("meshInstancesAFrame").GetInt32(),
                Is.EqualTo(FrameLoad.MeshInstancesAFrame + UploadRun.Count));
            Assert.That(buffers.GetProperty("publicationRows").GetInt32(),
                Is.EqualTo(SampleSceneModule.DefaultFigures));
        });

        // What the scene cost before it measured anything, in the log of whichever machine ran it: these are
        // full-size frames, and on a machine with no GPU they are what the test spends its time on.
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{PresentationSuite.FrameLoadName}: ready after {load.SetupFrames} setup frames, then {frames - WarmupDrivenByHand} measured, {load.FramesWhileTheGlyphsCameBack} of them while the refill's glyphs came back"));
    }

    /// <summary>
    /// The measured window really contains the resource work: a hundred pack textures of 1,024 by 1,024 read,
    /// decoded and carried to the GPU, a real font file read, the readouts' glyph atlas emptied and filled
    /// again, and the merged mesh-update shape carried over and drawn - all while the measured frames draw,
    /// none of it waited for by a frame, and the composition whole in every one of them
    /// (work/m4-frame-bench/goal.md, "Loading and refill remain inside the measured proof").
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoad_OverItsMeasuredWindow_LoadsItsArtReadsAFontAndRefillsTheAtlasWithoutWaiting()
    {
        using var load = SmallFrameLoad(modded: false);
        var run = load.Start(TimeProvider.System);

        var frames = DriveFramesUntil(
            run,
            () => load.ArtTexturesOnTheGpu == load.ArtTextures
                && load.FramesWhileTheGlyphsCameBack > 0
                && !load.GlyphsAreComingBack,
            "all art textures to reach the GPU and the glyph refill to span measured frames and finish");

        using var json = JsonDocument.Parse(load.Report());
        var work = json.RootElement.GetProperty("resourceWorkInTheMeasuredWindow");
        Assert.Multiple(() =>
        {
            Assert.That(
                work.GetProperty("artTexturesOnTheGpu").GetInt32(),
                Is.EqualTo(EngineSuite.ArtLoadTextures),
                $"after {frames} frames");
            Assert.That(work.GetProperty("artTexturesFailed").GetInt32(), Is.Zero);
            Assert.That(work.GetProperty("artTextureSide").GetInt32(), Is.EqualTo(1_024));

            // The load really spanned measured frames rather than finishing before them.
            Assert.That(work.GetProperty("framesWhileTheArtArrived").GetInt32(), Is.Positive);

            // A real font file read on the glyph thread, past the readouts' own two.
            Assert.That(work.GetProperty("fontsRead").GetInt32(), Is.GreaterThan(2));

            // The atlas emptied and filled again, over measured frames. How many frames that may cost is the
            // scene's own fault to find, at its own size and pace (FrameLoad.WhatTheResourceWorkSays): the
            // frames of this small scene are far shorter than those, and the glyph thread's work is not.
            Assert.That(work.GetProperty("atlasRefills").GetInt32(), Is.Positive);
            Assert.That(
                work.GetProperty("framesWhileTheGlyphsCameBack").GetInt32(),
                Is.Positive);
            Assert.That(load.GlyphsAreComingBack, Is.False, $"after {frames} frames");

            // The merged mesh-update shape, carried over and drawn.
            Assert.That(work.GetProperty("meshUpdateFinished").GetBoolean(), Is.True);
            Assert.That(work.GetProperty("newMeshesDrawn").GetInt32(), Is.EqualTo(UploadRun.Count));

            // Bounded uploads, and every texture of the window copied to the GPU away from the frames.
            Assert.That(
                work.GetProperty("mostUploadBytesAFrame").GetInt32(),
                Is.LessThanOrEqualTo(work.GetProperty("uploadBytesAFrameAllowed").GetInt32()));
            Assert.That(
                work.GetProperty("texturesCarriedOffTheFrameThread").GetInt64(),
                Is.GreaterThanOrEqualTo(EngineSuite.ArtLoadTextures));

            // The loading happens on the threads it belongs on, and their bytes are counted there.
            Assert.That(work.GetProperty("bytesTheLoadingThreadsAllocated").GetInt64(), Is.Positive);

            // And the composition was whole in every measured frame all the while.
            Assert.That(
                json.RootElement.GetProperty("everyMeasuredFrameDrew")
                    .GetProperty("framesShortOfTheWholeScene").GetInt32(),
                Is.Zero);
            Assert.That(
                load.Faults().Where(fault => !fault.StartsWith("the refilled atlas left", StringComparison.Ordinal)),
                Is.Empty);
        });

        // What the resource work cost in frames on whichever machine ran it, so a run that came close to the
        // frames a refill is allowed says so before it goes over them.
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{PresentationSuite.FrameLoadName}: {frames} frames, {load.FramesWhileTheArtArrived} while the art arrived, {load.FramesWhileTheGlyphsCameBack} of at most {FrameLoad.MostFramesARefillMayCost} while the refill's glyphs came back"));
    }

    /// <summary>
    /// A texture is on its way until the GPU holds it, not until its file is decoded. On a machine that draws
    /// in software a frame lasts long enough for every file to be decoded inside one, and the hosted Windows
    /// run said that no frame at all was drawn under the load it had carried for 200 of them (nightly run
    /// 52573731950).
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoad_WhoseArtIsAllDecodedWithinAFrame_CountsTheFramesThatStillCarryIt()
    {
        using var load = SmallFrameLoad(modded: false);
        var run = load.Start(TimeProvider.System);
        DriveFrames(run, WarmupDrivenByHand + FrameLoad.ResourceWorkAtMeasuredFrame);

        // The art is asked for by the thread a frame wakes, which may look before that frame is counted and
        // then waits for the next: frames are drawn until one has seen it on its way, and none after that.
        DriveFramesUntil(run, () => load.FramesWhileTheArtArrived > 0, "a frame with art on its way");
        Assert.That(
            SpinWait.SpinUntil(() => load.ArtTexturesDecoded == load.ArtTextures, GiveUpWaitingAfter),
            Is.True,
            "the art was never decoded");

        DriveFramesUntil(
            run, () => load.ArtTexturesOnTheGpu == load.ArtTextures, "all art textures to reach the GPU");

        // Each of them is two frames' whole allowance of upload, so they are on their way for more frames than
        // there are textures.
        Assert.That(load.FramesWhileTheArtArrived, Is.GreaterThan(load.ArtTextures));
    }

    /// <summary>
    /// A measured frame of the composition allocates nothing on the thread that draws it: the scene, the
    /// three load shapes and the publication read are all over caller-owned buffers (goal.md,
    /// <c>Performance</c>). Over the small scene, because what allocates does so whatever the frame's size.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoad_OverItsMeasuredFrames_AllocatesNothing()
    {
        using var load = SmallFrameLoad(modded: false);
        var run = load.Start(TimeProvider.System);

        var allocated = Allocation.Measure(
            WarmupBeforeCountingBytes, MeasuredFramesDrivenByHand * 4, frame => run(frame));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                load.MeasuredFrames,
                Is.EqualTo(WarmupBeforeCountingBytes + (MeasuredFramesDrivenByHand * 4) - WarmupDrivenByHand));
        });
    }

    /// <summary>
    /// The window waits for the art and for nothing else: it is wanted longer from the frame the textures are
    /// asked for until the GPU holds the last of them.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoad_UntilTheGpuHoldsEveryTexture_AsksForMoreFrames()
    {
        using var load = SmallFrameLoad(modded: false);
        var run = load.Start(TimeProvider.System);
        DriveFrames(run, WarmupDrivenByHand + FrameLoad.ResourceWorkAtMeasuredFrame);
        DriveFramesUntil(run, () => load.FramesWhileTheArtArrived > 0, "a frame with art on its way");
        var whileItArrived = load.MoreFramesNeeded;

        DriveFramesUntil(run, () => !load.MoreFramesNeeded, "the scene to stop asking for more frames");
        var onTheGpuWhenItStopped = load.ArtTexturesOnTheGpu;
        var framesWhenItStopped = load.MeasuredFrames;
        DriveFramesUntil(
            run, () => load.ArtTexturesOnTheGpu == load.ArtTextures, "all art textures to reach the GPU");
        DriveFrames(run, 1);

        // This small scene draws a frame in far less than a software driver takes to make a texture, so it can
        // reach the bound there, which the full scene is nowhere near (635 frames, nightly run 52856607883).
        // Nothing else may end the wait early.
        Assert.Multiple(() =>
        {
            Assert.That(whileItArrived, Is.True);
            Assert.That(
                onTheGpuWhenItStopped == load.ArtTextures
                    || framesWhenItStopped == FrameLoad.MostFramesTheArtMayTake,
                Is.True,
                $"it stopped asking after {framesWhenItStopped} frames with {onTheGpuWhenItStopped} textures there");
            Assert.That(load.MoreFramesNeeded, Is.False, "it still asks once every texture is there");
        });
    }

    /// <summary>
    /// A mesh has been replaced and the version it displaced released before any frame is measured. The
    /// runtime charges 32 bytes to the thread that first releases a buffer of the GPU's, and the replacement
    /// inside the measured window was that first one: every pass of the scene broke the zero-byte rule once,
    /// and was measured all over again.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoad_OnceStarted_HasReplacedAMeshBeforeAnyMeasuredFrame()
    {
        using var load = SmallFrameLoad(modded: false);

        load.Start(TimeProvider.System);

        Assert.Multiple(() =>
        {
            Assert.That(load.MeshesReplacedInSetup, Is.EqualTo(1));
            Assert.That(load.MeasuredFrames, Is.Zero);
        });
    }

    /// <summary>
    /// The views draw what the session completed and published: while the world runs, the publication tick
    /// the frames draw moves on with it, and every frame draws one. A static fixture beside a running world
    /// draws the same tick for ever and fails this.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FrameLoad_WhileTheWorldRuns_DrawsAPublicationThatMovesOn()
    {
        using var load = SmallFrameLoad(modded: false);
        var run = load.Start(TimeProvider.System);
        var first = load.LastShownTick;

        var frames = DriveFramesUntil(
            run, () => load.LastShownTick > first, $"a publication after tick {first}");

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.GreaterThanOrEqualTo(0));
            Assert.That(load.LastShownTick, Is.GreaterThan(first), $"after {frames} frames");
            Assert.That(load.FramesWithNoPublicationTick, Is.Zero);
            Assert.That(load.PublicationWaits, Is.Zero);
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
        DriveFrames(run, WarmupDrivenByHand + MeasuredFramesDrivenByHand);
        var paused = load.LastShownTick;
        DriveFrames(run, MeasuredFramesDrivenByHand);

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

        DriveFrames(run, WarmupDrivenByHand + MeasuredFramesDrivenByHand);

        using var json = JsonDocument.Parse(load.Report());
        var report = json.RootElement;
        var drawn = report.GetProperty("everyMeasuredFrameDrew");
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("variant").GetString(), Is.EqualTo(variant));
            Assert.That(
                report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Is.EqualTo(SamplePacks.LoadOrderFor(modded)));
            Assert.That(drawn.GetProperty("movingSprites").GetInt32(), Is.EqualTo(SmallSprites));
            Assert.That(drawn.GetProperty("figures").GetInt32(), Is.EqualTo(SampleSceneModule.DefaultFigures));
            Assert.That(drawn.GetProperty("glyphs").GetInt32(), Is.EqualTo(TextScreen.Glyphs));
            Assert.That(drawn.GetProperty("framesShortOfTheWholeScene").GetInt32(), Is.Zero);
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
        var buffers = FrameLoadBuffers.For(
            SmallSprites, EngineSuite.ArtLoadTextures, SmallWidth, SmallHeight);
        using var load = new FrameLoad(
            modded: false, SmallSprites, SmallWidth, SmallHeight,
            buffers with
            {
                SpritesAFrame = SmallSprites + SampleSceneModule.DefaultFigures + MeshField.SpritesAFrame
                    + TextScreen.Glyphs - 1,
            },
            _art);

        Assert.That(
            () => load.Start(TimeProvider.System),
            Throws.InvalidOperationException.With.Message.Contains("sprites"));
    }

    /// <summary>
    /// The picture <c>econ bench --pictures</c> leaves behind for the combined scene: the frame the pass last
    /// drew, through the engine's own encoder, which our reader decodes back to the scene's own size. It is
    /// the one picture the goal asks the owner to open, so a scene that saved nothing, or saved a picture of
    /// another size, would leave him nothing to look at (goal.md, "Open a saved combined-scene picture").
    /// </summary>
    [Test]
    [Category("Slow")]
    public void SavePicture_AfterAMeasuredFrame_WritesAPngOfTheSceneOurReaderDecodesToItsSize()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"mercator-frame-load-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            using var load = SmallFrameLoad(modded: false);
            var run = load.Start(TimeProvider.System);
            DriveFrames(run, WarmupDrivenByHand + MeasuredFramesDrivenByHand);
            var asked = Path.Combine(folder, "frame-load.png");

            var written = load.SavePicture(asked);

            var picture = new PngDecoder().Read(File.ReadAllBytes(written), written);
            Assert.Multiple(() =>
            {
                Assert.That(written, Is.EqualTo(asked));
                Assert.That(picture.Width, Is.EqualTo(SmallWidth));
                Assert.That(picture.Height, Is.EqualTo(SmallHeight));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private FrameLoad SmallFrameLoad(bool modded) =>
        new(modded, SmallSprites, SmallWidth, SmallHeight,
            FrameLoadBuffers.For(SmallSprites, EngineSuite.ArtLoadTextures, SmallWidth, SmallHeight),
            _art)
        {
            WarmupFrames = WarmupDrivenByHand,
        };

    // Frames driven by hand rather than measured: what these tests read is what the session and the views did
    // while they were drawn, not how long any of them took.
    private static void DriveFrames(Action<long> run, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            run(frame);
        }
    }

    // The same, stopping as soon as what the test waits for has happened: the frames after it are all alike,
    // and on a machine without a GPU each one of them costs real time.
    private static int DriveFramesUntil(Action<long> run, Func<bool> happened, string waitingFor)
    {
        var frames = 0;
        var started = Stopwatch.GetTimestamp();
        while (!happened())
        {
            if (Stopwatch.GetElapsedTime(started) >= GiveUpWaitingAfter)
            {
                Assert.Fail($"Timed out after {frames} frames waiting for {waitingFor}.");
            }

            run(frames);
            frames++;
        }

        return frames;
    }
}
