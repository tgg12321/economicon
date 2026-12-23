// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;

namespace Economicon.Cli;

// The art-load scene: the sprites-load scene, drawn while textures load by their pack:name ID from an art
// source and are carried to the GPU (goal.md, *Performance*). A sprite of each is drawn every frame from the
// first: while a texture is loading its sprite is skipped and counted, and the frame goes on without it, which
// is what the scenario measures (docs/design, section 4.2).
public sealed partial class SpritesLoad
{
    /// <summary>The side of the corner of an art texture each of its sprites draws, in pixels.</summary>
    public const int ArtSpriteSide = 64;

    // One sprite's worth of space between two art sprites, so each is drawn whole over the scene below it.
    private const int ArtSpacing = ArtSpriteSide * 2;

    // Opaque white: an art sprite's pixels are then the texture's own, which is what the scene is drawn to
    // show (progress.md, T3 on premultiplied alpha).
    private static readonly Rgba ArtTint = new(255, 255, 255, 255);

    // The textures asked for by their pack:name ID, which load while the scene draws; empty in the scene
    // without art.
    private readonly ArtTexture[] _art;

    // The slowest frame on each side of the load and how many frames came after it: a measurement counts the
    // hitches of a whole pass, and these say whether they belong to the frames the art was still arriving in
    // (progress.md, T7).
    private TimeSpan _slowestWhileTheArtArrived;
    private TimeSpan _slowestAfterTheArtArrived;
    private long _framesAfterTheArtArrived;

    /// <summary>
    /// The scenario's own scene, drawn while the textures of <paramref name="art"/> are read from
    /// <paramref name="source"/> and carried to the GPU. The loads are asked for at setup, before the first
    /// frame: a frame never asks for one and never waits for one.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not start, or could not draw this scene.</exception>
    public SpritesLoad(IReadOnlyList<NamespacedId> art, ArtSource source)
        : this(SceneSprites, SceneWidth, SceneHeight, art, source)
    {
    }

    /// <summary>The same scene at another size, for a caller that waits for the art and not for the drawing.</summary>
    internal SpritesLoad(IReadOnlyList<NamespacedId> art, ArtSource source, (int Sprites, int Width, int Height) scene)
        : this(scene.Sprites, scene.Width, scene.Height, art, source)
    {
    }

    /// <summary>
    /// The textures asked for by their ID, in the order they were asked for, each saying whether it has
    /// loaded, whether it failed, and what its decode and its upload took.
    /// </summary>
    public IReadOnlyList<ArtTexture> ArtTextures => _art;

    /// <summary>
    /// The times a frame of this scene found the handoff of staged texture rows held by another thread, which
    /// the scene reports as evidence that the frame path never waits for a load.
    /// </summary>
    public long TimesAFrameBlockedOnTheTextureHandoff => _renderer.TimesAFrameBlockedOnTheTextureHandoff;

    /// <summary>
    /// The slowest frame drawn while a texture was still on its way, by the renderer's own frame time; zero
    /// in the scene without art and before the first frame.
    /// </summary>
    public TimeSpan SlowestFrameWhileTheArtArrived => _slowestWhileTheArtArrived;

    /// <summary>The slowest frame drawn once every texture had reached the GPU, by the same clock.</summary>
    public TimeSpan SlowestFrameAfterTheArtArrived => _slowestAfterTheArtArrived;

    /// <summary>
    /// The frames drawn once every texture had reached the GPU, which says how much of a pass the slowest
    /// frame after the load was chosen from.
    /// </summary>
    public long FramesAfterTheArtArrived => _framesAfterTheArtArrived;

    // Every load asked for at once, so they queue on the renderer's loading thread and arrive over the frames
    // that follow rather than all before the first.
    private static ArtTexture[] AskForTheArt(Renderer renderer, IReadOnlyList<NamespacedId> ids)
    {
        var art = new ArtTexture[ids.Count];
        for (var texture = 0; texture < art.Length; texture++)
        {
            art[texture] = renderer.LoadTexture(ids[texture]);
        }

        return art;
    }

    // One sprite an art texture, a grid of them over the target, each drawing the texture's own corner at one
    // texel to the pixel: the scene never needs to know how large an art file is. A texture whose pixels have
    // not arrived is skipped by the renderer and counted in the frame's report.
    private void DrawTheArt()
    {
        var columns = Math.Max(1, _width / ArtSpacing);
        var slots = columns * Math.Max(1, _height / ArtSpacing);
        for (var texture = 0; texture < _art.Length; texture++)
        {
            var slot = texture % slots;
            _renderer.DrawSprite(
                RenderPass.Scene,
                _art[texture],
                SpriteMaterial,
                new Sprite(
                    new Vector2(slot % columns * ArtSpacing, slot / columns * ArtSpacing),
                    new Vector2(ArtSpriteSide, ArtSpriteSide),
                    new TexelRect(0, 0, ArtSpriteSide, ArtSpriteSide),
                    ArtTint,
                    Textures + texture));
        }
    }

    // The pending flag belongs to the submission, even if several completions arrive together.
    private readonly bool[] _pending = new bool[RendererSettings.DefaultFramesInFlight];
    private long _nextArtFrame;

    private void NoteWhereTheFrameSatAroundTheLoad(FrameReport frame)
    {
        if (_art.Length == 0)
        {
            return;
        }

        if (_nextArtFrame == 0)
        {
            _nextArtFrame = frame.SubmittedFrame;
        }

        CollectArtTimes(frame.CompletedFrame);
        _pending[frame.SubmittedFrame % _pending.Length] = frame.TexturesPending > 0;
        if (frame.TexturesPending == 0)
        {
            _framesAfterTheArtArrived++;
        }
    }

    internal void FinishArtTimes()
    {
        if (_lastFrame is null)
        {
            return;
        }

        if (_lastFrame.CompletedFrame < _lastFrame.SubmittedFrame)
        {
            _renderer.WaitForSubmittedFrames();
        }

        CollectArtTimes(_lastFrame.CompletedFrame);
    }

    private void CollectArtTimes(long completed)
    {
        while (_nextArtFrame <= completed)
        {
            var elapsed = _renderer.CompletedFrameTime(_nextArtFrame);
            if (_pending[_nextArtFrame % _pending.Length])
            {
                if (elapsed > _slowestWhileTheArtArrived)
                {
                    _slowestWhileTheArtArrived = elapsed;
                }
            }
            else if (elapsed > _slowestAfterTheArtArrived)
            {
                _slowestAfterTheArtArrived = elapsed;
            }

            _nextArtFrame++;
        }
    }
}
