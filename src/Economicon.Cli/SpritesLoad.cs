// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The <c>sprites-load</c> scenario: a tick that draws one frame of 100,000 moving sprites over 8 textures
/// into a 2,560 by 1,440 offscreen target. It reaches the GPU only through <see cref="IRenderer"/>, as a
/// presentation mod does. Public so the tests and the suite can run it, as <see cref="FieldImageLoad"/> is.
/// </summary>
/// <remarks>
/// The renderer, the target, the textures and the sprites' positions are all made at setup, and the textures
/// are carried to the GPU before the first tick, so a tick moves every sprite, draws them and waits for the
/// GPU and nothing else. The scene's shape is the one goal.md's budget was measured at
/// (work/m4-render-core/progress.md, T1).
/// </remarks>
public sealed partial class SpritesLoad : IDisposable
{
    /// <summary>How many sprites the scenario's own frame draws (goal.md, <c>Performance</c>).</summary>
    public const int SceneSprites = 100_000;

    /// <summary>How wide the scenario's own offscreen target is, in pixels.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>How tall the scenario's own offscreen target is, in pixels.</summary>
    public const int SceneHeight = 1_440;

    /// <summary>
    /// How many textures the sprites are drawn from. The sprites are batched by texture, so this is also how
    /// many draw calls a frame of the scene makes.
    /// </summary>
    public const int Textures = 8;

    /// <summary>The side of each texture, in texels: a grid of <see cref="SpriteSide"/> tiles.</summary>
    public const int TextureSide = 256;

    /// <summary>The side of every sprite, in pixels, and of each tile of a texture.</summary>
    public const int SpriteSide = 32;

    // The tiles of one texture: each its own colour inside a one-pixel border, so a sprite drawing the wrong
    // sub-rectangle shows as the wrong colour and one drawn a texel off shows the border.
    private const int TilesPerSide = TextureSide / SpriteSide;
    private const int TilesPerTexture = TilesPerSide * TilesPerSide;

    // How far a sprite moves on each axis in a frame: between a third of a pixel and two, so no sprite's
    // pixels are the ones it covered last frame and none of them crosses the target in a few frames
    // (progress.md, T1).
    private const float SlowestStep = 1f / 3f;
    private const float FastestStep = 2f;

    // How many different steps the scene draws from. A prime, so the step a sprite gets does not line up
    // with the texture it gets or the tile it keeps.
    private const int Steps = 53;

    private static readonly Rgba ClearColour = new(16, 24, 40, 255);

    // Point sampling: a sprite's pixels are then the texture's own texels (progress.md, T1).
    private static readonly Material SpriteMaterial = new(TextureFilter.Nearest);

    private readonly App _app;
    private readonly JsonLinesLog _log;
    private readonly Renderer _renderer;
    private readonly OffscreenTarget _target;
    private readonly Texture[] _textures;

    // The sprites' state, one array per field rather than one array of sprites: the move below walks all of
    // them in step, and every array is made once, so a tick allocates nothing.
    private readonly Vector2[] _positions;
    private readonly Vector2[] _steps;
    private readonly int _width;
    private readonly int _height;

    private FrameReport? _lastFrame;

    // Made when the first picture is asked for and not before: a pass that was not asked for pictures starts
    // no thread for them. A scene is drawn on one thread, so nothing races to make it.
    private PictureWrites? _pictures;

    /// <summary>The scenario's own scene, on the GPU device of an <see cref="App"/> of its own.</summary>
    /// <exception cref="PlatformException">SDL could not start, or could not draw this scene.</exception>
    public SpritesLoad()
        : this(SceneSprites, SceneWidth, SceneHeight)
    {
    }

    /// <summary>
    /// A scene of <paramref name="sprites"/> sprites on a <paramref name="width"/> by
    /// <paramref name="height"/> target, for a caller that wants the tick without the scenario's size: the
    /// work is the same at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer than one sprite, or a target that does not hold one sprite with room to move.
    /// </exception>
    /// <exception cref="PlatformException">SDL could not start, or could not draw this scene.</exception>
    public SpritesLoad(int sprites, int width, int height)
        : this(sprites, width, height, [], art: null)
    {
    }

    // The one path to the scene, with or without art loading while it draws: the art mode's own constructor
    // and everything it draws are in SpritesLoad.Art.cs.
    private SpritesLoad(
        int sprites, int width, int height, IReadOnlyList<NamespacedId> artIds, ArtSource? art)
    {
        ThrowIfTheSceneCannotBeDrawn(sprites, width, height);
        _width = width;
        _height = height;
        _positions = new Vector2[sprites];
        _steps = new Vector2[sprites];
        StartTheSprites(width, height);

        // SDL is process-wide and a half-built scene would hold it for good, so whatever was made before a
        // failure is released here rather than waiting for a caller that has no object to dispose.
        var app = new App();
        JsonLinesLog? log = null;
        Renderer? renderer = null;
        OffscreenTarget? target = null;
        var textures = new Texture[Textures];
        ArtTexture[] artTextures = [];
        var built = false;
        try
        {
            log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            renderer = RendererOf(app, sprites + artIds.Count, log, art);
            target = renderer.CreateOffscreenTarget(width, height);
            for (var texture = 0; texture < Textures; texture++)
            {
                textures[texture] = renderer.CreateTexture(TextureSide, TextureSide, TilesOf(texture));
            }

            CarryTheTexturesToTheGpu(renderer, target, textures);

            // After the scene's own textures are on the GPU, so no load competes with them for the bytes a
            // frame carries: the art is what the measured frames load (progress.md, T7).
            artTextures = AskForTheArt(renderer, artIds);
            built = true;
        }
        finally
        {
            if (!built)
            {
                Release(app, log, renderer, target, textures);
            }
        }

        _app = app;
        _log = log;
        _renderer = renderer;
        _target = target;
        _textures = textures;
        _art = artTextures;
    }

    /// <summary>SDL's name for the GPU backend the scene drew on, for the pass's report.</summary>
    public string? GpuBackend => _app.GpuBackend;

    /// <summary>The GPU the scene drew on, for the pass's report.</summary>
    public string? GpuDevice => _app.GpuDevice;

    /// <summary>
    /// The frames this load has drawn; none until the first tick. A pass that skipped a tick or ran one twice
    /// reaches another number, so the count says which ticks really ran.
    /// </summary>
    public long FramesRun { get; private set; }

    /// <summary>
    /// The sprites every frame so far reported drawn, which is the scene's own count a frame; zero until the
    /// first tick. A frame that skipped a sprite for an unfinished upload would leave it short, so the sum
    /// says the measured frames really drew the load.
    /// </summary>
    public long SpritesDrawn { get; private set; }

    /// <summary>
    /// The report of the last frame as one JSON object, or the JSON <c>null</c> before the first frame. The
    /// JSON is built here and nowhere else, so a measured frame never pays for it
    /// (<see cref="FrameReport.ToJson"/>).
    /// </summary>
    public string LastFrameJson => _lastFrame?.ToJson() ?? "null";

    /// <summary>Where each sprite is now, in the target's own pixels from its left top corner.</summary>
    public ReadOnlySpan<Vector2> Positions => _positions;

    /// <summary>
    /// The bytes the renderer's upload thread has allocated, so a measurement of a frame counts that thread's
    /// bytes beside the frame thread's: the scene's textures are on the GPU before the first frame, so a
    /// measured frame leaves this where it was.
    /// </summary>
    public long BytesTheUploadThreadAllocated => _renderer.BytesTheUploadThreadAllocated;

    /// <summary>Moves every sprite and draws one frame of them, waiting for the GPU to finish it.</summary>
    /// <exception cref="PlatformException">SDL would not draw the frame.</exception>
    public void RunTick()
    {
        Move();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(_width, _height));
        Draw();
        var report = _renderer.EndFrame();
        _lastFrame = report;
        NoteWhereTheFrameSatAroundTheLoad(report);
        FramesRun++;
        SpritesDrawn += report.SpritesDrawn;
    }

    /// <summary>
    /// Writes the frame the scene last drew to <paramref name="path"/> as a PNG and answers with the path it
    /// wrote, so <c>econ bench --pictures</c> reports a file that is there. The pixels are read back on this
    /// thread and encoded on the writer's own, and this waits for that: a picture is asked for after a pass,
    /// never between measured frames (<see cref="PictureWrites"/>).
    /// </summary>
    /// <exception cref="IOException">The picture could not be written at that path.</exception>
    /// <exception cref="PlatformException">The target's pixels could not be read back.</exception>
    public string SavePicture(string path)
    {
        var pictures = _pictures ??= new PictureWrites();
        pictures.Save(_target, path);
        pictures.WaitForEveryPicture();
        return path;
    }

    /// <summary>
    /// Releases the scene's GPU objects and shuts SDL down, so a second pass of the scenario may start its
    /// own <see cref="App"/>: only one may exist in a process at a time.
    /// </summary>
    public void Dispose()
    {
        // Before the target it reads from, and before the App whose device that target belongs to.
        _pictures?.Dispose();
        _pictures = null;
        Release(_app, _log, _renderer, _target, _textures);
    }

    // The renderer of the scene: room for every sprite a frame draws, the art's among them, and the art
    // source the loads read their files through, or none in the scene without art.
    private static Renderer RendererOf(App app, int sprites, JsonLinesLog log, ArtSource? art) =>
        new(
            app,
            new RendererSettings(
                RendererSettings.DefaultFramesInFlight, sprites, RendererSettings.DefaultUploadBytesPerFrame),
            log,
            art);

    // In the reverse of the order they were made, and tolerant of what a half-built scene left unmade: the
    // textures and the target belong to the renderer's device, which belongs to the App.
    private static void Release(
        App app, JsonLinesLog? log, Renderer? renderer, OffscreenTarget? target, Texture[] textures)
    {
        foreach (var texture in textures)
        {
            texture?.Dispose();
        }

        target?.Dispose();
        renderer?.Dispose();
        log?.Dispose();
        app.Dispose();
    }

    // Each sprite moves on both axes every frame and turns round at the target's edges, so the scene's work
    // is the same on frame one and frame a thousand.
    private void Move()
    {
        var acrossLimit = _width - SpriteSide;
        var downLimit = _height - SpriteSide;
        for (var sprite = 0; sprite < _positions.Length; sprite++)
        {
            ref var position = ref _positions[sprite];
            ref var step = ref _steps[sprite];
            position.X = Bounced(position.X + step.X, acrossLimit, ref step.X);
            position.Y = Bounced(position.Y + step.Y, downLimit, ref step.Y);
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

    // Every sprite of the frame, its texture taken in turn and its sort key the texture's number, so the
    // sorted order gathers each texture's sprites together and the frame draws one batch a texture.
    private void Draw()
    {
        for (var sprite = 0; sprite < _positions.Length; sprite++)
        {
            var texture = sprite % Textures;
            var tile = (sprite / Textures) % TilesPerTexture;
            _renderer.DrawSprite(
                RenderPass.Scene,
                _textures[texture],
                SpriteMaterial,
                new Sprite(
                    _positions[sprite],
                    new Vector2(SpriteSide, SpriteSide),
                    new TexelRect(
                        tile % TilesPerSide * SpriteSide, tile / TilesPerSide * SpriteSide, SpriteSide, SpriteSide),
                    TintOf(sprite),
                    texture));
        }

        DrawTheArt();
    }

    // Empty frames until every texture's pixels are on the GPU: a sprite of a texture that is not ready is
    // skipped, so without this the measured frames would draw less and less of the scene (progress.md, T7).
    private static void ThrowIfTheSceneCannotBeDrawn(int sprites, int width, int height)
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

    // Where each sprite starts and how fast it goes, which never change again: a tick only moves them.
    private void StartTheSprites(int width, int height)
    {
        for (var sprite = 0; sprite < _positions.Length; sprite++)
        {
            _positions[sprite] = StartOf(sprite, width, height);
            _steps[sprite] = StepOf(sprite);
        }
    }

    private static void CarryTheTexturesToTheGpu(
        Renderer renderer, OffscreenTarget target, Texture[] textures)
    {
        while (Array.Exists(textures, texture => !texture.IsReady))
        {
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.EndFrame();
        }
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
    // the texture it came from. Opaque, so premultiplied alpha leaves the colour as it is (progress.md, T3).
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
