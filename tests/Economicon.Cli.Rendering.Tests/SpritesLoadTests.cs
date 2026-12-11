// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The <c>sprites-load</c> scenario's tick: one frame of moving sprites drawn offscreen through the public
/// render API. What the renderer draws is pinned by its own pixel tests (Economicon.Render.Tests); what is
/// checked here is that a tick really draws every sprite of the scene in one batch per texture, that every
/// sprite moves and stays on the target, that a frame allocates nothing, and that the frame's report comes
/// back as one JSON object.
/// </summary>
// One App at a time in a process, and a frame's bytes are measured here, so this fixture never runs beside
// another. One scene for the whole fixture, for the same reason: a second would be a second App.
[NonParallelizable]
public class SpritesLoadTests
{
    // The zero-allocation criterion of goal.md's *Zero allocation and benchmark*: ten thousand sprites, every
    // one moving, into a small target with the frame report filled. The whole fixture draws that scene, so
    // the GPU device and the textures are made once.
    private const int Sprites = 10_000;

    // Small enough that a frame of it on a software GPU stays well inside a fast test's second, and not
    // square, so a width and a height swapped anywhere would show in the report below.
    private const int Width = 160;
    private const int Height = 96;

    // Few frames, because the owner games on this PC while agents work and every frame here waits for the
    // GPU: a frame that allocates allocates on every one of them, so six measured frames say as much as sixty
    // and a busy GPU cannot push this test past the fast tier's second.
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 6;

    // Enough frames that a sprite of the slowest step has moved several pixels, and that the faster ones have
    // reached an edge and turned round.
    private const int ManyFrames = 12;

    private SpritesLoad _load;
    private string _jsonBeforeTheFirstFrame;

    [OneTimeSetUp]
    public void DrawTheScene()
    {
        _load = new SpritesLoad(Sprites, Width, Height);

        // Read here and not in a test of its own: a second scene would be a second App, which SDL allows
        // only one of at a time, and the GPU device one costs is a second of the fast tier.
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load.Dispose();

    [Test]
    public void RunTick_OneFrame_DrawsEverySpriteOfTheSceneInOneBatchPerTexture()
    {
        _load.RunTick();

        using var report = JsonDocument.Parse(_load.LastFrameJson);
        var frame = report.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(Sprites));
            Assert.That(frame.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
            Assert.That(frame.GetProperty("batches").GetInt32(), Is.EqualTo(SpritesLoad.Textures));
            Assert.That(frame.GetProperty("drawCalls").GetInt32(), Is.EqualTo(SpritesLoad.Textures));
            Assert.That(frame.GetProperty("targetWidth").GetInt32(), Is.EqualTo(Width));
            Assert.That(frame.GetProperty("targetHeight").GetInt32(), Is.EqualTo(Height));
        });
    }

    // The textures are carried to the GPU before the first tick, so a measured frame draws them instead of
    // skipping them (work/m4-render-core/progress.md, T7): a scene whose setup forgot the wait would report
    // every sprite skipped above and nothing drawn here.
    [Test]
    public void RunTick_TwoFrames_CountBothFramesSpritesAsDrawn()
    {
        var framesBefore = _load.FramesRun;
        var spritesBefore = _load.SpritesDrawn;

        _load.RunTick();
        _load.RunTick();

        Assert.That(_load.FramesRun - framesBefore, Is.EqualTo(2));
        Assert.That(_load.SpritesDrawn - spritesBefore, Is.EqualTo(2L * Sprites));
    }

    // Every sprite moves every frame, which is what the scene exists to measure, and none of them leaves the
    // target: a sprite that drifted off it would stop costing the GPU anything and the load would quietly
    // measure less and less work (goal.md, *Performance*). The starts and the steps are fixed, so this is the
    // same arithmetic on every machine and every run.
    [Test]
    public void RunTick_AfterManyFrames_HasMovedEverySpriteAndKeptItOnTheTarget()
    {
        var before = _load.Positions.ToArray();

        for (var frame = 0; frame < ManyFrames; frame++)
        {
            _load.RunTick();
        }

        var after = _load.Positions.ToArray();
        Assert.That(after.Where((position, sprite) => position == before[sprite]), Is.Empty);
        Assert.That(after.Where(OffTheTarget), Is.Empty);
    }

    // goal.md, *Zero allocation and benchmark*: a frame of ten thousand moving sprites with the report filled
    // allocates exactly nothing, which is the bench's own rule for the scenario.
    [Test]
    public void RunTick_TenThousandMovingSprites_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => _load.RunTick());

        Assert.That(allocated, Is.Zero);
    }

    // The report is built only where it is asked for, so a scene that has drawn nothing has no report to
    // give rather than throwing on one (goal.md, *Frame time and frame report*).
    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    [Test]
    public void TheScenariosOwnScene_IsTheOneTheBudgetWasMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SpritesLoad.SceneSprites, Is.EqualTo(100_000));
            Assert.That(SpritesLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(SpritesLoad.SceneHeight, Is.EqualTo(1_440));
            Assert.That(SpritesLoad.Textures, Is.EqualTo(8));
            Assert.That(SpritesLoad.TextureSide, Is.EqualTo(256));
            Assert.That(SpritesLoad.SpriteSide, Is.EqualTo(32));
        });
    }

    // These never reach the GPU: the scene is judged before an App is started, so they cost no device.
    [TestCase(0, Width, Height)]
    [TestCase(-1, Width, Height)]
    [TestCase(Sprites, 0, Height)]
    [TestCase(Sprites, Width, -1)]
    public void Constructor_ASceneWithNoSpritesOrNoTarget_IsRefused(int sprites, int width, int height) =>
        Assert.That(
            () => new SpritesLoad(sprites, width, height), Throws.TypeOf<ArgumentOutOfRangeException>());

    // The scene needs room for a sprite to move in: a target no larger than one sprite would leave every
    // sprite pinned to the one position it started at, and the load would measure a still picture.
    [Test]
    public void Constructor_ATargetNoLargerThanOneSprite_IsRefusedNamingTheSpritesSize() =>
        Assert.That(
            () => new SpritesLoad(Sprites, SpritesLoad.SpriteSide, SpritesLoad.SpriteSide),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(
                SpritesLoad.SpriteSide.ToString(CultureInfo.InvariantCulture)));

    private static bool OffTheTarget(Vector2 position) =>
        position.X < 0
        || position.X > Width - SpritesLoad.SpriteSide
        || position.Y < 0
        || position.Y > Height - SpritesLoad.SpriteSide;
}
