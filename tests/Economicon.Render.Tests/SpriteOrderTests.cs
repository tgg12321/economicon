// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// One App at a time in a process, and allocation is measured here, so this fixture never runs beside another.
[NonParallelizable]
public class SpriteOrderTests
{
    // Wide enough for 200 sprites each one pixel right of the last, and short enough that a frame on a
    // software GPU stays well inside a fast test's 1 s.
    private const int TargetWidth = 256;
    private const int TargetHeight = 32;

    // The 200 sprites of goal.md: each one pixel right of the last, so a one-pixel strip of every one of
    // them stays visible and the pixels say in what order they were drawn.
    private const int Sprites = 200;
    private const int SpriteSide = 8;
    private const int SpriteTop = 8;

    // The batching tests' load: sprites over 8 textures, with the sort keys that keep each texture's
    // sprites together, so one texture is one batch.
    private const int Textures = 8;
    private const int BatchedSprites = 10_000;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private Texture[] _textures;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheAppTheTargetAndTheTextures()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(_app, Settings, _log);
            _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);

            // One opaque texel each, a colour of its own: a sprite shows which texture it was drawn from, and
            // nothing else, so the pixels name the sprite that drew them.
            _textures = new Texture[Textures];
            for (var texture = 0; texture < Textures; texture++)
            {
                var colour = Colour(texture);
                _textures[texture] = _renderer.CreateTexture(1, 1, new byte[] { colour.Red, colour.Green, colour.Blue, colour.Alpha });
            }

            _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];

            // The frames that carry every texture's pixels to the GPU, so the tests below draw them rather than
            // having them skipped (T7).
            Uploads.Finish(_renderer, _target, _textures);
        }
        catch
        {
            DisposeTheTexturesTheTargetAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTexturesTheTargetAndTheApp()
    {
        try
        {
            try
            {
                foreach (var texture in _textures ?? [])
                {
                    texture?.Dispose();
                }

                _target?.Dispose();
            }
            finally
            {
                try
                {
                    _renderer?.Dispose();
                }
                finally
                {
                    _log?.Dispose();
                }
            }
        }
        finally
        {
            _app?.Dispose();
        }
    }

    // Room for the second batching test's two materials over 10,000 sprites each.
    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            (2 * BatchedSprites) + Sprites,
            RendererSettings.DefaultUploadBytesPerFrame);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    private static Material PointSampled => new(TextureFilter.Nearest);

    private static Material Smoothed => new(TextureFilter.Linear);

    private static OrthographicCamera InPixels => OrthographicCamera.OverPixels(TargetWidth, TargetHeight);

    // 200 sprites alternating between two textures, each a pixel right of the last, submitted in the exact
    // reverse of their sort keys: the pixels show the sort keys' order, so submission order cannot have won.
    // Keys a step of 1 apart use the lowest byte of a key alone; a step of 16,777,213 spreads them over all
    // four bytes and over both signs, which is where a sort one byte at a time can go wrong.
    [Test]
    public void Frame_WithSortKeysAgainstSubmissionOrder_DrawsEverySpriteInSortKeyOrder(
        [Values(1, 16_777_213)] int keyStep)
    {
        DrawTheStrip(keyStep);

        Assert.That(ColumnsOtherThanTheSortKeysOrder(), Is.Zero);
    }

    // Two textures alternating every sprite in the sorted order is 199 changes, so the pass may cut 200
    // batches and no more: one draw call per run of sprites sharing a texture and a material.
    [Test]
    public void Frame_With200SpritesAlternatingTwoTextures_CutsAtMostOneBatchMoreThanTheTextureChanges()
    {
        var scene = DrawTheStrip(keyStep: 1).Passes[(int)RenderPass.Scene];

        Assert.That(scene.SpritesDrawn, Is.EqualTo(Sprites));
        Assert.That(scene.Batches, Is.LessThanOrEqualTo(TextureOrMaterialChangesInTheStrip() + 1));
    }

    // Equal keys keep the order they were given in, so the sprite submitted last is the one on top.
    [TestCase(0, 1)]
    [TestCase(1, 0)]
    public void Frame_WithTwoSpritesOfTheSameSortKey_LeavesTheOneSubmittedLastOnTop(int first, int second)
    {
        const int SameKey = 7;
        var over = new PixelBlock(16, SpriteTop, SpriteSide, SpriteSide);

        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);
        _renderer.DrawSprite(RenderPass.Scene, _textures[first], PointSampled, OnTop(SameKey));
        _renderer.DrawSprite(RenderPass.Scene, _textures[second], PointSampled, OnTop(SameKey));
        _renderer.EndFrame();
        _target.ReadPixels(_pixels);

        var last = Colour(second);
        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, over, last.Red, last.Green, last.Blue, last.Alpha),
            Is.Zero);
    }

    // Keys below zero are keys like any other: three sprites nested on one centre, the widest with the
    // lowest key, submitted in none of those orders, leave each one's ring showing.
    [Test]
    public void Frame_WithNegativeAndPositiveSortKeys_DrawsFromTheLowestKeyToTheHighest()
    {
        const int Bottom = -7;
        const int Middle = 0;
        const int Top = 5;

        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);
        _renderer.DrawSprite(RenderPass.Scene, _textures[2], PointSampled, Nested(8, Top));
        _renderer.DrawSprite(RenderPass.Scene, _textures[0], PointSampled, Nested(24, Bottom));
        _renderer.DrawSprite(RenderPass.Scene, _textures[1], PointSampled, Nested(16, Middle));
        _renderer.EndFrame();
        _target.ReadPixels(_pixels);

        Assert.That(OtherThanTheTextureOf(MiddleOf(8), 2), Is.Zero);
        Assert.That(OtherThanTheTextureOf(RingOf(8, 16), 1), Is.Zero);
        Assert.That(OtherThanTheTextureOf(RingOf(16, 24), 0), Is.Zero);
    }

    // 10,000 sprites over 8 textures, interleaved as they are submitted and gathered by their sort keys: one
    // texture is one run of the sorted order, so the pass cuts 8 batches and tells the GPU to draw 8 times.
    [Test]
    public void Frame_With10000SpritesOverEightTexturesGatheredByTheirKeys_DrawsExactlyOncePerTexture()
    {
        var scene = DrawBatched(materials: 1).Passes[(int)RenderPass.Scene];

        TestContext.Out.WriteLine($"{scene.SpritesDrawn} sprites in {scene.DrawCalls} draw calls");
        Assert.Multiple(() =>
        {
            Assert.That(scene.SpritesDrawn, Is.EqualTo(BatchedSprites));
            Assert.That(scene.Batches, Is.EqualTo(Textures));
            Assert.That(scene.DrawCalls, Is.EqualTo(Textures));
        });
    }

    // The same sprites again through a second material: a batch is cut by the material as well as the
    // texture, so each texture's sprites fall into one run per material and the pass draws exactly twice
    // per texture. An upper bound would pass on a renderer that ignored the material altogether.
    [Test]
    public void Frame_WithASecondMaterialOverTheSameTextures_DrawsExactlyOncePerTextureAndMaterial()
    {
        var scene = DrawBatched(materials: 2).Passes[(int)RenderPass.Scene];

        TestContext.Out.WriteLine($"{scene.SpritesDrawn} sprites in {scene.DrawCalls} draw calls");
        Assert.Multiple(() =>
        {
            Assert.That(scene.SpritesDrawn, Is.EqualTo(2 * BatchedSprites));
            Assert.That(scene.Batches, Is.EqualTo(2 * Textures));
            Assert.That(scene.DrawCalls, Is.EqualTo(2 * Textures));
        });
    }

    // Sorting and batching run on the frame thread every frame, so they must take no memory at all.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Frame_SortingAndBatchingFrameAfterFrame_AllocatesNothing(int depth)
    {
        using var renderer = new Renderer(_app, Settings with { FramesInFlight = depth }, _log);
        // As few frames as the other frame loops in this project, for the same reason: a frame is slow where
        // the GPU is software, and only the very first frame was ever seen to allocate.
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;

        // Keys the frame's own number turns around, so every frame really sorts and really cuts its batches
        // somewhere else than the frame before.
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            renderer.BeginFrame(_target, ClearColour, clears: 1);
            renderer.UseCamera(RenderPass.Scene, InPixels);
            for (var sprite = 0; sprite < Sprites; sprite++)
            {
                var key = ((sprite * 37) + frame) % Sprites;
                renderer.DrawSprite(
                    RenderPass.Scene,
                    _textures[sprite % Textures],
                    sprite % 2 == 0 ? PointSampled : Smoothed,
                    new Sprite(
                        new Vector2(sprite % TargetWidth, SpriteTop),
                        new Vector2(SpriteSide, SpriteSide),
                        new TexelRect(0, 0, 1, 1),
                        White,
                        key));
            }

            renderer.EndFrame();
        });

        Assert.That(allocated, Is.Zero);
    }

    // Eight distinct colours, far enough apart that no two can be mistaken for one another.
    private static Rgba Colour(int texture) =>
        new((byte)(31 + (texture * 32)), (byte)(255 - (texture * 32)), (byte)(texture * 17), byte.MaxValue);

    // The sprite of the strip whose key says where it is drawn: a pixel right of the one before it, from
    // the texture its own number picks. Its key rises with its number, around zero, by the given step.
    private static Sprite InTheStrip(int number, int keyStep) =>
        new(
            new Vector2(number, SpriteTop),
            new Vector2(SpriteSide, SpriteSide),
            new TexelRect(0, 0, 1, 1),
            White,
            (number - (Sprites / 2)) * keyStep);

    // A square sprite of the given side, centred on the target's middle and pixel-aligned, of one texel.
    private static Sprite Nested(int side, int key) =>
        new(
            new Vector2((TargetWidth - side) / 2, (TargetHeight - side) / 2),
            new Vector2(side, side),
            new TexelRect(0, 0, 1, 1),
            White,
            key);

    private static PixelBlock MiddleOf(int side) =>
        new((TargetWidth - side) / 2, (TargetHeight - side) / 2, side, side);

    // The strip of the larger of two squares nested on one centre that lies above the smaller one.
    private static PixelBlock RingOf(int inner, int outer) =>
        new((TargetWidth - inner) / 2, (TargetHeight - outer) / 2, inner, (outer - inner) / 2);

    private static Sprite OnTop(int key) =>
        new(
            new Vector2(16, SpriteTop),
            new Vector2(SpriteSide, SpriteSide),
            new TexelRect(0, 0, 1, 1),
            White,
            key);

    // The strip's sprites alternate between the first two textures, so the sorted order changes texture at
    // every sprite but the first.
    private static int TextureOfTheStrip(int number) => number % 2;

    // What the promised order leaves in a column: the sprites are drawn in key order, each 8 pixels wide at
    // the pixel its key names, so the last to cover a column is the one that starts there. Past the last
    // sprite's start only that sprite is left, and past its right edge the clear colour.
    private static Rgba ExpectedInColumn(int column) => column switch
    {
        < Sprites => Colour(TextureOfTheStrip(column)),
        < Sprites - 1 + SpriteSide => Colour(TextureOfTheStrip(Sprites - 1)),
        _ => ClearColour,
    };

    private static int TextureOrMaterialChangesInTheStrip()
    {
        var changes = 0;
        for (var number = 1; number < Sprites; number++)
        {
            if (TextureOfTheStrip(number) != TextureOfTheStrip(number - 1))
            {
                changes++;
            }
        }

        return changes;
    }

    // The strip, submitted in the exact reverse of its sort keys.
    private FrameReport DrawTheStrip(int keyStep)
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);
        for (var number = Sprites - 1; number >= 0; number--)
        {
            _renderer.DrawSprite(
                RenderPass.Scene,
                _textures[TextureOfTheStrip(number)],
                PointSampled,
                InTheStrip(number, keyStep));
        }

        var report = _renderer.EndFrame();
        _target.ReadPixels(_pixels);
        return report;
    }

    // Sprites over every texture, interleaved as they are submitted, with sort keys that gather each
    // texture's sprites (and each material's, where there are two) into one run of the sorted order.
    private FrameReport DrawBatched(int materials)
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);
        for (var sprite = 0; sprite < BatchedSprites; sprite++)
        {
            var texture = sprite % Textures;
            for (var material = 0; material < materials; material++)
            {
                _renderer.DrawSprite(
                    RenderPass.Scene,
                    _textures[texture],
                    material == 0 ? PointSampled : Smoothed,
                    new Sprite(
                        new Vector2(sprite % TargetWidth, SpriteTop),
                        new Vector2(1, 1),
                        new TexelRect(0, 0, 1, 1),
                        White,
                        (material * Textures) + texture));
            }
        }

        var report = _renderer.EndFrame();
        _target.ReadPixels(_pixels);
        return report;
    }

    // How many pixels of a block are not exactly one texture's colour.
    private int OtherThanTheTextureOf(PixelBlock block, int texture)
    {
        var colour = Colour(texture);
        return Pixels.CountOtherThan(
            _pixels, TargetWidth, block, colour.Red, colour.Green, colour.Blue, colour.Alpha);
    }

    // How many of the target's columns do not hold, over the strip's rows, exactly the colour the promised
    // order leaves there.
    private int ColumnsOtherThanTheSortKeysOrder()
    {
        var wrong = 0;
        for (var column = 0; column < TargetWidth; column++)
        {
            var expected = ExpectedInColumn(column);
            var others = Pixels.CountOtherThan(
                _pixels,
                TargetWidth,
                new PixelBlock(column, SpriteTop, 1, SpriteSide),
                expected.Red,
                expected.Green,
                expected.Blue,
                expected.Alpha);
            if (others > 0)
            {
                TestContext.Out.WriteLine($"column {column}: {others} of {SpriteSide} pixels are not {expected}");
                wrong++;
            }
        }

        return wrong;
    }
}
