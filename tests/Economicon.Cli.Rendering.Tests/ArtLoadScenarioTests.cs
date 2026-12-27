// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The scenario <c>econ bench engine-render</c> runs while a hundred pack textures load: its frames are the
/// sprites-load scene, its art is generated before the first frame, and its report says what each texture's
/// decode and upload cost. One suite for the whole fixture: the art is generated once, and the scene builds an
/// App of its own, which SDL allows one of in a process at a time.
/// </summary>
[NonParallelizable]
public class ArtLoadScenarioTests
{
    // A load has stopped, and fails here instead of hanging the gate, once this many frames and this long have
    // both gone by with no texture arriving. Frames alone cannot say so: the threads that decode and stage the
    // art run beside them, and a busy machine draws any number of frames before it runs those threads (CI,
    // Linux: 98 of 100 textures after 1,000 frames).
    private const int FramesWithoutATextureThatMeanStuck = 1_000;
    private static readonly TimeSpan TimeWithoutATextureThatMeansStuck = TimeSpan.FromMinutes(2);

    // The frames a texture that has reported itself ready may take to be drawn by one. A texture is ready when
    // its upload completed, which a frame sees at its next submission, so the lag is the frames in flight and
    // a handful of handovers; longer than this and it is not a lag but a texture that never arrived.
    private const int FramesForTheLastTextureToReachAFrame = 64;

    private static readonly (int Sprites, int Width, int Height) FullScene =
        (SpritesLoad.SceneSprites, SpritesLoad.SceneWidth, SpritesLoad.SceneHeight);

    // Waiting for a hundred textures takes hundreds of frames, and at full size they took 26 minutes on a CI
    // machine without a GPU. The test that ticks once draws the full scene; the textures are full size in both.
    private static readonly (int Sprites, int Width, int Height) SmallScene = (1_000, 320, 180);

    private EngineSuite _engine = null!;
    private BenchmarkScenario _scenario = null!;

    [OneTimeSetUp]
    public void CreateTheSuite()
    {
        _engine = new EngineSuite();
        _scenario = _engine.Scenarios()
            .Single(one => string.Equals(one.Name, EngineSuite.ArtLoadName, StringComparison.Ordinal));
    }

    [OneTimeTearDown]
    public void DisposeTheSuite() => _engine.Dispose();

    // Slow: a hundred 1,024 by 1,024 files are generated, read and decoded, and a frame of 100,000 sprites at
    // 2,560 by 1,440 is milliseconds on a GPU and seconds on a software one. The measured frames and the
    // budget are proved by the owner's own run (progress.md, T7), not here.
    [Test]
    [Category("Slow")]
    public void ArtLoadScenario_TickedWhileItsTexturesAreStillLoading_DrawsTheSceneWithoutWaitingForThem()
    {
        _engine.ArtLoadScene = FullScene;
        var runTick = _scenario.Start(TimeProvider.System);
        runTick(0);

        var frame = FrameOf(_scenario);
        Assert.That(frame.GetProperty("completedFrame").GetInt64(),
            Is.LessThan(frame.GetProperty("submittedFrame").GetInt64()));
        Assert.Multiple(() =>
        {
            Assert.That(
                frame.GetProperty("spritesDrawn").GetInt32(),
                Is.GreaterThanOrEqualTo(SpritesLoad.SceneSprites),
                "the scene's own sprites are on the GPU before the first frame, so the frame draws them all");
            Assert.That(
                frame.GetProperty("spritesSkipped").GetInt32(),
                Is.GreaterThan(0),
                "the art cannot have loaded in one frame, so its sprites are skipped and not waited for");
            Assert.That(
                frame.GetProperty("spritesDrawn").GetInt32() + frame.GetProperty("spritesSkipped").GetInt32(),
                Is.EqualTo(SpritesLoad.SceneSprites + EngineSuite.ArtLoadTextures));
            Assert.That(frame.GetProperty("texturesFailed").GetInt32(), Is.Zero);
        });
    }

    [Test]
    [Category("Slow")]
    public void ArtLoadScenario_OnceEveryTextureHasReachedTheGpu_DrawsThemAllAndSaysWhatEachCost()
    {
        _engine.ArtLoadScene = SmallScene;
        var runTick = _scenario.Start(TimeProvider.System);
        var nextFrame = RunUntilTheArtIsReady(runTick);

        // The frame that carried the last texture's rows to the GPU had already drawn when it became ready,
        // so the frames go on until one of them has drawn with the whole load behind it. How many that takes
        // is the renderer's own handover of staged rows and not a number this test may assume: on a busy PC a
        // frame after the last texture reported itself ready still had one on its way (progress.md, T18).
        var frames = RunUntilAFrameHasDrawnTheWholeLoad(runTick, nextFrame);

        var frame = FrameOf(_scenario);
        var report = JsonDocument.Parse(_scenario.LastTickJson?.Invoke() ?? "null");
        var textures = report.RootElement.GetProperty("textures");
        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
            Assert.That(
                frame.GetProperty("spritesDrawn").GetInt32(),
                Is.EqualTo(SmallScene.Sprites + EngineSuite.ArtLoadTextures));
            Assert.That(
                frame.GetProperty("drawCalls").GetInt32(),
                Is.EqualTo(SpritesLoad.Textures + EngineSuite.ArtLoadTextures),
                "each art texture is a batch of its own, after the scene's own eight");
            Assert.That(frame.GetProperty("texturesLoaded").GetInt32(), Is.EqualTo(EngineSuite.ArtLoadTextures));
            Assert.That(textures.GetArrayLength(), Is.EqualTo(EngineSuite.ArtLoadTextures));
            foreach (var texture in textures.EnumerateArray())
            {
                Assert.That(texture.GetProperty("id").GetString(), Does.StartWith("bench:"));
                Assert.That(texture.GetProperty("decodeMilliseconds").GetDouble(), Is.GreaterThan(0));
                Assert.That(texture.GetProperty("uploadMilliseconds").GetDouble(), Is.GreaterThan(0));
            }

            // Every art texture was copied to the GPU on a thread that was not running frames. The handoff
            // takes no lock a frame can wait on, so there is no wait of a frame's left to count here; what
            // this says instead is where the copying happened (work/frame-handoff/questions.md, A3).
            Assert.That(
                report.RootElement.GetProperty("texturesCarriedOffTheFrameThread").GetInt64(),
                Is.GreaterThanOrEqualTo(EngineSuite.ArtLoadTextures));
            Assert.That(_scenario.Faults?.Invoke(), Is.Empty);

            // Where the slow frames of a pass sat and what the runtime took from them: a measurement counts
            // hitches over the whole pass, and only these say whether they belong to the load or go on after
            // it, and whether a garbage collection is what they were (progress.md, T7).
            var counts = _scenario.Counts?.Invoke() ?? throw new InvalidOperationException("no counts");
            Assert.That(counts["frames-after-the-art-arrived"], Is.GreaterThan(0), $"after {frames} frames");
            Assert.That(counts["slowest-frame-after-the-art-arrived-microseconds"], Is.GreaterThan(0));
            Assert.That(counts["slowest-frame-while-the-art-arrived-microseconds"], Is.GreaterThan(0));
            Assert.That(counts["collections-of-generation-2"], Is.GreaterThanOrEqualTo(0));
            Assert.That(counts["collection-pause-microseconds"], Is.GreaterThanOrEqualTo(0));
        });

        report.Dispose();
    }

    // The frame report of the last frame the scenario drew, which its JSON carries under its own name beside
    // the per-texture times.
    private static JsonElement FrameOf(BenchmarkScenario scenario)
    {
        using var report = JsonDocument.Parse(scenario.LastTickJson?.Invoke() ?? "null");
        return report.RootElement.GetProperty("frame").Clone();
    }

    // Draws on from the frame after the art reported itself ready until a frame has drawn every texture with
    // none of them still on its way, and says how many frames that took in all.
    private long RunUntilAFrameHasDrawnTheWholeLoad(Action<long> runTick, long nextFrame)
    {
        for (var frame = nextFrame; frame < nextFrame + FramesForTheLastTextureToReachAFrame; frame++)
        {
            runTick(frame);
            var counts = _scenario.Counts?.Invoke() ?? throw new InvalidOperationException("no counts");
            if (counts["frames-after-the-art-arrived"] > 0
                && FrameOf(_scenario).GetProperty("texturesLoaded").GetInt32() == EngineSuite.ArtLoadTextures)
            {
                return frame + 1;
            }
        }

        var last = FrameOf(_scenario);
        Assert.Fail(FormattableString.Invariant(
            $"every one of the {EngineSuite.ArtLoadTextures} textures reported itself ready, but no frame in the {FramesForTheLastTextureToReachAFrame} after that drew the whole load: the last drew {last.GetProperty("texturesLoaded").GetInt32()} of them and skipped {last.GetProperty("spritesSkipped").GetInt32()} sprites."));
        return 0;
    }

    // Draws until every texture is on the GPU and says which frame comes next.
    private long RunUntilTheArtIsReady(Action<long> runTick)
    {
        var ready = 0;
        var frameOfTheLastArrival = 0L;
        var sinceTheLastArrival = Stopwatch.StartNew();
        for (var frame = 0L; ; frame++)
        {
            runTick(frame);
            var readyNow = _engine.ArtLoadTexturesReady;
            if (readyNow == EngineSuite.ArtLoadTextures)
            {
                return frame + 1;
            }

            if (readyNow > ready)
            {
                ready = readyNow;
                frameOfTheLastArrival = frame;
                sinceTheLastArrival.Restart();
            }
            else if (frame - frameOfTheLastArrival >= FramesWithoutATextureThatMeanStuck
                && sinceTheLastArrival.Elapsed >= TimeWithoutATextureThatMeansStuck)
            {
                Assert.Fail(
                    $"{ready} of {EngineSuite.ArtLoadTextures} textures reached the GPU, the last at frame {frameOfTheLastArrival}, and none in the {sinceTheLastArrival.Elapsed.TotalSeconds:0} s and {frame - frameOfTheLastArrival} frames since: {string.Join(' ', _scenario.Faults?.Invoke() ?? [])}");
            }
        }
    }
}
