// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// Scratch: what a frame-load frame's sprite submission costs, one sprite at a time against a run of a
// texture. Deleted once its numbers are in progress.md (T16).
[NonParallelizable]
[Category("Slow")]
public class SpriteRunScratch
{
    private const int Width = 2560;
    private const int Height = 1440;
    private const int Textures = 8;
    private const int TextureSide = 64;
    private const int SpriteSide = 16;
    private const int Sprites = 100_000;
    private const int PerTexture = Sprites / Textures;

    private App _app = null!;
    private JsonLinesLog _log = null!;
    private Renderer _renderer = null!;
    private OffscreenTarget _target = null!;
    private Texture[] _textures = null!;

    [OneTimeSetUp]
    public void Create()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _renderer = new Renderer(
            _app,
            new RendererSettings(RendererSettings.DefaultFramesInFlight, Sprites + 16, RendererSettings.DefaultUploadBytesPerFrame),
            _log);
        _target = _renderer.CreateOffscreenTarget(Width, Height);
        _textures = new Texture[Textures];
        var pixels = new byte[TextureSide * TextureSide * OffscreenTarget.BytesPerPixel];
        Array.Fill(pixels, (byte)200);
        for (var texture = 0; texture < Textures; texture++)
        {
            _textures[texture] = _renderer.CreateTexture(TextureSide, TextureSide, pixels);
        }

        Uploads.Finish(_renderer, _target, _textures);
    }

    [OneTimeTearDown]
    public void Release()
    {
        foreach (var texture in _textures)
        {
            texture?.Dispose();
        }

        _target?.Dispose();
        _renderer?.Dispose();
        _log?.Dispose();
        _app?.Dispose();
    }

    [Test]
    public void WhatTheSubmissionCosts()
    {
        var byTexture = new Sprite[Textures][];
        for (var texture = 0; texture < Textures; texture++)
        {
            byTexture[texture] = new Sprite[PerTexture];
            for (var sprite = 0; sprite < PerTexture; sprite++)
            {
                byTexture[texture][sprite] = SpriteAt(texture, sprite);
            }
        }

        var positions = new Vector2[Sprites];
        var steps = new Vector2[Sprites];
        var flat = new Sprite[Sprites];
        for (var sprite = 0; sprite < Sprites; sprite++)
        {
            positions[sprite] = new Vector2((sprite * 7) % (Width - SpriteSide), (sprite * 13) % (Height - SpriteSide));
            steps[sprite] = new Vector2(0.7f, 1.3f);
            flat[sprite] = SpriteAt(sprite % Textures, sprite);
        }

        TestContext.Out.WriteLine($"backend {_app.GpuBackend}, device {_app.GpuDevice}");
        Paired(
            "today (positions moved, interleaved, one at a time)",
            () => MoveAndDrawToday(positions, steps),
            "positions moved, texture-major, one at a time",
            () => MoveAndDrawByTexture(positions, steps));
        Paired(
            "today (positions moved, interleaved, one at a time)",
            () => MoveAndDrawToday(positions, steps),
            "records moved, texture-major, a run a texture",
            () => MoveAndDrawInRuns(flat, steps));
        Paired(
            "prebuilt records, interleaved, one at a time",
            () => Interleaved(byTexture),
            "prebuilt records, texture-major, a run a texture",
            () => Runs(byTexture));
    }

    // Alternating pairs in one loop, so the drift of a machine in use falls out of the ratio: each round
    // times both shapes back to back and the report is the median of the per-round ratios.
    private void Paired(string whatA, Action drawA, string whatB, Action drawB)
    {
        const int WarmUp = 4;
        const int Rounds = 40;
        var a = new double[Rounds];
        var b = new double[Rounds];
        var ratio = new double[Rounds];
        for (var round = 0; round < WarmUp + Rounds; round++)
        {
            var tookA = OneFrame(drawA);
            var tookB = OneFrame(drawB);
            if (round >= WarmUp)
            {
                a[round - WarmUp] = tookA;
                b[round - WarmUp] = tookB;
                ratio[round - WarmUp] = tookB / tookA;
            }
        }

        Array.Sort(a);
        Array.Sort(b);
        Array.Sort(ratio);
        TestContext.Out.WriteLine(
            $"{whatB} against {whatA}: ratio median {ratio[Rounds / 2]:F3}, lowest {ratio[0]:F3}, highest {ratio[Rounds - 1]:F3}; "
            + $"A median {a[Rounds / 2]:F0} us lowest {a[0]:F0} us; B median {b[Rounds / 2]:F0} us lowest {b[0]:F0} us");
    }

    private double OneFrame(Action draw)
    {
        _renderer.BeginFrame(_target, new Rgba(0, 0, 0, 255), clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(Width, Height));
        var before = Stopwatch.GetTimestamp();
        draw();
        var took = Stopwatch.GetElapsedTime(before).TotalMicroseconds;
        var report = _renderer.EndFrame();
        Assert.That(report.SpritesDrawn, Is.EqualTo(Sprites));
        return took;
    }

    private static Sprite SpriteAt(int texture, int sprite) =>
        new(
            new Vector2((sprite * 7) % (Width - SpriteSide), (sprite * 13) % (Height - SpriteSide)),
            new Vector2(SpriteSide, SpriteSide),
            new TexelRect(0, 0, SpriteSide, SpriteSide),
            new Rgba(255, 255, 255, 255),
            texture);

    private void Interleaved(Sprite[][] byTexture)
    {
        for (var sprite = 0; sprite < PerTexture; sprite++)
        {
            for (var texture = 0; texture < Textures; texture++)
            {
                _renderer.DrawSprite(RenderPass.Scene, _textures[texture], Material, byTexture[texture][sprite]);
            }
        }
    }

    private void Runs(Sprite[][] byTexture)
    {
        for (var texture = 0; texture < Textures; texture++)
        {
            _renderer.DrawSprites(RenderPass.Scene, _textures[texture], Material, byTexture[texture]);
        }
    }

    // Today's shape: the position moved in place, then a sprite built in the draw loop, textures interleaved.
    private void MoveAndDrawToday(Vector2[] positions, Vector2[] steps)
    {
        for (var sprite = 0; sprite < positions.Length; sprite++)
        {
            ref var position = ref positions[sprite];
            ref var step = ref steps[sprite];
            position.X = Bounced(position.X + step.X, Width - SpriteSide, ref step.X);
            position.Y = Bounced(position.Y + step.Y, Height - SpriteSide, ref step.Y);
        }

        for (var sprite = 0; sprite < positions.Length; sprite++)
        {
            var texture = sprite % Textures;
            _renderer.DrawSprite(
                RenderPass.Scene,
                _textures[texture],
                Material,
                new Sprite(
                    positions[sprite],
                    new Vector2(SpriteSide, SpriteSide),
                    new TexelRect(0, 0, SpriteSide, SpriteSide),
                    new Rgba(255, 255, 255, 255),
                    texture));
        }
    }

    // The position moved in place and the sprite built in the draw loop, as today, but the positions stored
    // texture-major so each texture's sprites are one contiguous walk.
    private void MoveAndDrawByTexture(Vector2[] positions, Vector2[] steps)
    {
        for (var sprite = 0; sprite < positions.Length; sprite++)
        {
            ref var position = ref positions[sprite];
            ref var step = ref steps[sprite];
            position.X = Bounced(position.X + step.X, Width - SpriteSide, ref step.X);
            position.Y = Bounced(position.Y + step.Y, Height - SpriteSide, ref step.Y);
        }

        for (var texture = 0; texture < Textures; texture++)
        {
            var from = texture * PerTexture;
            for (var sprite = from; sprite < from + PerTexture; sprite++)
            {
                _renderer.DrawSprite(
                    RenderPass.Scene,
                    _textures[texture],
                    Material,
                    new Sprite(
                        positions[sprite],
                        new Vector2(SpriteSide, SpriteSide),
                        new TexelRect(0, 0, SpriteSide, SpriteSide),
                        new Rgba(255, 255, 255, 255),
                        texture));
            }
        }
    }

    // The shape a run needs: the whole record moved in place, stored texture-major, one run a texture.
    private void MoveAndDrawInRuns(Sprite[] records, Vector2[] steps)
    {
        for (var sprite = 0; sprite < records.Length; sprite++)
        {
            ref var record = ref records[sprite];
            ref var step = ref steps[sprite];
            record = record with
            {
                Position = new Vector2(
                    Bounced(record.Position.X + step.X, Width - SpriteSide, ref step.X),
                    Bounced(record.Position.Y + step.Y, Height - SpriteSide, ref step.Y)),
            };
        }

        for (var texture = 0; texture < Textures; texture++)
        {
            _renderer.DrawSprites(
                RenderPass.Scene, _textures[texture], Material, records.AsSpan(texture * PerTexture, PerTexture));
        }
    }

    private static float Bounced(float at, float limit, ref float step)
    {
        if (at < 0)
        {
            step = -step;
            return -at;
        }

        if (at > limit)
        {
            step = -step;
            return (2 * limit) - at;
        }

        return at;
    }

    private static Material Material => new(TextureFilter.Nearest);

}
