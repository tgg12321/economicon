// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;

namespace Mercator.Cli;

// The art-load scene: the sprites-load scene, drawn while textures load by their pack:name ID from an art
// source and are carried to the GPU (goal.md, *Performance*). A sprite of each is drawn every frame from the
// first: while a texture is loading its sprite is skipped and counted, and the frame goes on without it, which
// is what the scenario measures (docs/design, section 4.2).
public sealed partial class SpritesLoad
{
    /// <summary>The side of the corner of an art texture each of its sprites draws, in pixels.</summary>
    public const int ArtSpriteSide = ArtField.SpriteSide;

    // The textures asked for by their pack:name ID, which load while the scene draws; empty in the scene
    // without art.
    private readonly ArtField _art;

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
    public IReadOnlyList<ArtTexture> ArtTextures => _art.AskedFor;

    /// <summary>
    /// How many textures this scene carried to the GPU on a thread that was not running its frames, which the
    /// scene reports as evidence that the frame path does the copying for no load of its own.
    /// </summary>
    public long TexturesCarriedOffTheFrameThread => _renderer.TexturesCarriedOffTheFrameThread;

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

    /// <summary>
    /// Whether the last frame skipped a sprite because its texture was still on its way to the GPU. It
    /// allocates nothing, so a pass may ask between two of its frames.
    /// </summary>
    internal bool ArtIsStillArriving => _lastFrame is { SpritesSkipped: > 0 };

    // Every load asked for at once, so they queue on the renderer's loading thread and arrive over the frames
    // that follow rather than all before the first.
    private static ArtField AskForTheArt(Renderer renderer, IReadOnlyList<NamespacedId> ids)
    {
        var art = new ArtField(ids);
        art.AskForThem(renderer);
        return art;
    }

    // The grid of art sprites over the scene's own, which the field draws and the renderer skips a texture of
    // whose pixels have not arrived, counting it in the frame's report.
    private void DrawTheArt() =>
        _art.Draw(_renderer, RenderPass.Scene, SpriteMaterial, _width, _height, firstSortKey: Textures);

    // The pending flag belongs to the submission, even if several completions arrive together.
    private readonly bool[] _pending = new bool[RendererSettings.DefaultFramesInFlight];
    private long _nextArtFrame;

    private void NoteWhereTheFrameSatAroundTheLoad(FrameReport frame)
    {
        if (_art.Textures == 0)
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
