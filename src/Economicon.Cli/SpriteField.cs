// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// The moving sprites the drawn benchmarks measure: 100,000 of them over 8 textures, each stepping and
/// turning round at the target's edges every frame. It owns the positions, the steps and the textures and
/// draws through <see cref="IRenderer"/> alone, so the same field is the whole of
/// <see cref="SpritesLoad"/>'s scene and one part of the combined <c>frame-load</c> frame
/// (work/m4-frame-bench/goal.md, <c>frame-load</c>).
/// </summary>
/// <remarks>
/// The arrays are made when the field is, before any GPU device exists, so a size nothing can draw is
/// refused before SDL starts. The textures are made when a renderer first offers itself
/// (<see cref="Prepare"/>), because that is the earliest a host hands one over, and a frame drawn before
/// their pixels arrive skips the sprites of the textures that are missing: a caller waits for
/// <see cref="Ready"/> before it measures.
/// </remarks>
internal sealed class SpriteField : IDisposable
{
    /// <summary>How many sprites the drawn scenes move and draw (goal.md, <c>Performance</c>).</summary>
    internal const int SceneSprites = 100_000;

    /// <summary>
    /// How many textures the sprites are drawn from. The sprites are batched by texture, so this is also how
    /// many draw calls the field makes in a frame.
    /// </summary>
    internal const int Textures = 8;

    /// <summary>The side of each texture, in texels: a grid of <see cref="SpriteSide"/> tiles.</summary>
    internal const int TextureSide = 256;

    /// <summary>The side of every sprite, in pixels, and of each tile of a texture.</summary>
    internal const int SpriteSide = 32;

    // The tiles of one texture: each its own colour inside a one-pixel border, so a sprite drawing the wrong
    // sub-rectangle shows as the wrong colour and one drawn a texel off shows the border.
    private const int TilesPerSide = TextureSide / SpriteSide;
    private const int TilesPerTexture = TilesPerSide * TilesPerSide;

    // How far a sprite moves on each axis in a frame: between a third of a pixel and two, so no sprite's
    // pixels are the ones it covered last frame and none of them crosses the target in a few frames
    // (work/m4-render-core/progress.md, T1).
    private const float SlowestStep = 1f / 3f;
    private const float FastestStep = 2f;

    // How many different steps the scene draws from. A prime, so the step a sprite gets does not line up
    // with the texture it gets or the tile it keeps.
    private const int Steps = 53;

    // Point sampling: a sprite's pixels are then the texture's own texels (work/m4-render-core/progress.md, T1).
    private static readonly Material SpriteMaterial = new(TextureFilter.Nearest);

    // The sprites as the renderer takes them, grouped by texture so each texture's sprites are one run of
    // one span (IRenderer.DrawSprites), and their steps beside them. Only a sprite's position changes from
    // frame to frame, so the move below rewrites these records in place; both arrays are made once, so a
    // frame allocates nothing.
    private readonly Sprite[] _drawn;
    private readonly Vector2[] _steps;
    private readonly int[] _runFrom = new int[Textures];
    private readonly int[] _runLength = new int[Textures];
    private readonly Texture[] _textures = new Texture[Textures];
    private readonly int _width;
    private readonly int _height;

    /// <summary>
    /// A field of <paramref name="sprites"/> sprites moving over a <paramref name="width"/> by
    /// <paramref name="height"/> target. No GPU resource is made here.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer than one sprite, or a target that does not hold one sprite with room to move.
    /// </exception>
    internal SpriteField(int sprites, int width, int height)
    {
        ThrowIfTheFieldCannotBeDrawn(sprites, width, height);
        _width = width;
        _height = height;
        _drawn = new Sprite[sprites];
        _steps = new Vector2[sprites];

        // Laid out texture by texture, taking the sprites of each texture in the order the field numbers
        // them: the renderer draws equal sort keys in the order it was given them, and a sprite's key is its
        // texture, so this is the same picture as one call a sprite in the field's own order, in 8 calls.
        var at = 0;
        for (var texture = 0; texture < Textures; texture++)
        {
            _runFrom[texture] = at;
            for (var sprite = texture; sprite < sprites; sprite += Textures)
            {
                var tile = (sprite / Textures) % TilesPerTexture;
                _drawn[at] = new Sprite(
                    StartOf(sprite, width, height),
                    new Vector2(SpriteSide, SpriteSide),
                    new TexelRect(
                        tile % TilesPerSide * SpriteSide, tile / TilesPerSide * SpriteSide, SpriteSide, SpriteSide),
                    TintOf(sprite),
                    texture);
                _steps[at] = StepOf(sprite);
                at++;
            }

            _runLength[texture] = at - _runFrom[texture];
        }
    }

    /// <summary>How many sprites one frame of the field draws.</summary>
    internal int Sprites => _drawn.Length;

    /// <summary>
    /// Every sprite as it is drawn now, grouped by texture rather than in the order the field numbers them.
    /// </summary>
    internal ReadOnlySpan<Sprite> Drawn => _drawn;

    /// <summary>
    /// The sprites drawn from one texture, which is what the field hands the renderer in one call. The runs
    /// of the eight textures together are every sprite the field holds, each in exactly one of them.
    /// </summary>
    internal ReadOnlySpan<Sprite> RunOf(int texture) => _drawn.AsSpan(_runFrom[texture], _runLength[texture]);

    /// <summary>
    /// Whether every texture's pixels have reached the GPU. A sprite of a texture that has not arrived is
    /// skipped and counted, so a pass that measured before this holds would draw less than the field says.
    /// </summary>
    internal bool Ready => !Array.Exists(_textures, texture => texture is not { IsReady: true });

    /// <summary>
    /// Makes the field's textures on <paramref name="renderer"/>, once. A host hands a renderer over inside
    /// a frame alone, so a view calls this on the frame it first draws.
    /// </summary>
    internal void Prepare(IRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        if (_textures[0] is not null)
        {
            return;
        }

        for (var texture = 0; texture < Textures; texture++)
        {
            _textures[texture] = renderer.CreateTexture(TextureSide, TextureSide, TilesOf(texture));
        }
    }

    /// <summary>
    /// Moves every sprite and draws all of them into the scene pass, one run a texture. The caller gives
    /// that pass its camera; nothing here allocates.
    /// </summary>
    internal void MoveAndDraw(IRenderer renderer)
    {
        Move();
        for (var texture = 0; texture < Textures; texture++)
        {
            renderer.DrawSprites(
                RenderPass.Scene,
                _textures[texture],
                SpriteMaterial,
                RunOf(texture));
        }
    }

    public void Dispose()
    {
        foreach (var texture in _textures)
        {
            texture?.Dispose();
        }
    }

    // A sprite of the field is SpriteSide pixels on a side and moves every frame, so a target no larger than
    // one sprite has nowhere to move it.
    private static void ThrowIfTheFieldCannotBeDrawn(int sprites, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sprites, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (width <= SpriteSide || height <= SpriteSide)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                $"{width} by {height}",
                $"A sprite of this scene is {SpriteSide} by {SpriteSide} pixels and moves every frame, so the "
                + "target has to be larger than one sprite on both sides.");
        }
    }

    // Each sprite moves on both axes every frame and turns round at the target's edges, so the field's work
    // is the same on frame one and frame a thousand.
    private void Move()
    {
        var acrossLimit = _width - SpriteSide;
        var downLimit = _height - SpriteSide;
        for (var sprite = 0; sprite < _drawn.Length; sprite++)
        {
            ref var drawn = ref _drawn[sprite];
            ref var step = ref _steps[sprite];
            var across = Bounced(drawn.Position.X + step.X, acrossLimit, ref step.X);
            var down = Bounced(drawn.Position.Y + step.Y, downLimit, ref step.Y);
            drawn = drawn with { Position = new Vector2(across, down) };
        }
    }

    // A sprite's place on one axis after a step, reflected back inside the target and turned round when it
    // reached an edge. The step is never more than the limit, so one reflection is always enough.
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

    // The sprites spread over the whole target rather than piled in a corner, so the frame's fill is the
    // whole target's. The two primes keep a sprite's start off the grid its texture and tile come from.
    private static Vector2 StartOf(int sprite, int width, int height) =>
        new(sprite * 37 % (width - SpriteSide), sprite * 53 % (height - SpriteSide));

    // A step between a third of a pixel and two, on each axis, signed so the sprites do not all drift the
    // same way.
    private static Vector2 StepOf(int sprite)
    {
        var across = SlowestStep + ((FastestStep - SlowestStep) * (sprite % Steps) / (Steps - 1));
        var down = SlowestStep + ((FastestStep - SlowestStep) * (sprite * 7 % Steps) / (Steps - 1));
        return new Vector2(sprite % 2 == 0 ? across : -across, sprite % 3 == 0 ? down : -down);
    }

    // An opaque tint of the sprite's own, so the frame's pixels depend on every sprite drawn and not only on
    // the texture it came from. Opaque, so premultiplied alpha leaves the colour as it is
    // (work/m4-render-core/progress.md, T3).
    private static Rgba TintOf(int sprite) =>
        new((byte)(128 + (sprite % 128)), (byte)(128 + (sprite * 3 % 128)), (byte)(128 + (sprite * 5 % 128)), 255);

    // One texture: a grid of tiles, each tile one colour inside a one-pixel border of its own.
    private static byte[] TilesOf(int texture)
    {
        var pixels = new byte[TextureSide * TextureSide * OffscreenTarget.BytesPerPixel];
        for (var y = 0; y < TextureSide; y++)
        {
            for (var x = 0; x < TextureSide; x++)
            {
                var tile = ((y / SpriteSide) * TilesPerSide) + (x / SpriteSide);
                var border = x % SpriteSide is 0 or SpriteSide - 1 || y % SpriteSide is 0 or SpriteSide - 1;
                var at = ((y * TextureSide) + x) * OffscreenTarget.BytesPerPixel;
                pixels[at] = border ? (byte)255 : (byte)(tile * 4);
                pixels[at + 1] = border ? (byte)255 : (byte)(texture * 31);
                pixels[at + 2] = border ? (byte)255 : (byte)(255 - (tile * 4));
                pixels[at + 3] = 255;
            }
        }

        return pixels;
    }
}
