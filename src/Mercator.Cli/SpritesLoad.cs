// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;
using Microsoft.Extensions.Logging;

namespace Mercator.Cli;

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
    public const int SceneSprites = SpriteField.SceneSprites;

    /// <summary>How wide the scenario's own offscreen target is, in pixels.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>How tall the scenario's own offscreen target is, in pixels.</summary>
    public const int SceneHeight = 1_440;

    /// <summary>
    /// How many textures the sprites are drawn from. The sprites are batched by texture, so this is also how
    /// many draw calls a frame of the scene makes.
    /// </summary>
    public const int Textures = SpriteField.Textures;

    /// <summary>The side of each texture, in texels: a grid of <see cref="SpriteSide"/> tiles.</summary>
    public const int TextureSide = SpriteField.TextureSide;

    /// <summary>The side of every sprite, in pixels, and of each tile of a texture.</summary>
    public const int SpriteSide = SpriteField.SpriteSide;

    private static readonly Rgba ClearColour = new(16, 24, 40, 255);

    // Point sampling, for the art sprites this scene draws beside the field's own: the field tells the
    // renderer the same thing about its sprites (SpriteField).
    private static readonly Material SpriteMaterial = new(TextureFilter.Nearest);

    private readonly App _app;
    private readonly JsonLinesLog _log;
    private readonly Renderer _renderer;
    private readonly OffscreenTarget _target;

    // The moving sprites themselves, which this scene and the combined frame draw the same way.
    private readonly SpriteField _field;
    private readonly int _width;
    private readonly int _height;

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
        _width = width;
        _height = height;

        // Before the App: a size nothing can draw is refused with no GPU device made and SDL never started.
        var field = new SpriteField(sprites, width, height);

        // SDL is process-wide and a half-built scene would hold it for good, so whatever was made before a
        // failure is released here rather than waiting for a caller that has no object to dispose.
        var app = new App();
        JsonLinesLog? log = null;
        Renderer? renderer = null;
        OffscreenTarget? target = null;
        ArtField? artTextures = null;
        var built = false;
        try
        {
            log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            renderer = RendererOf(app, sprites + artIds.Count, log, art);
            target = renderer.CreateOffscreenTarget(width, height);
            field.Prepare(renderer);
            CarryTheTexturesToTheGpu(renderer, target, field);

            // After the scene's own textures are on the GPU, so no load competes with them for the bytes a
            // frame carries: the art is what the measured frames load (progress.md, T7).
            artTextures = AskForTheArt(renderer, artIds);
            built = true;
        }
        finally
        {
            if (!built)
            {
                Release(app, log, renderer, target, field);
            }
        }

        _app = app;
        _log = log;
        _renderer = renderer;
        _target = target;
        _field = field;
        _art = artTextures!;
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

    /// <summary>Every sprite of the field as it is drawn now, grouped by the texture it is drawn from.</summary>
    public ReadOnlySpan<Sprite> Drawn => _field.Drawn;

    /// <summary>
    /// The bytes the renderer's upload thread has allocated, so a measurement of a frame counts that thread's
    /// bytes beside the frame thread's: the scene's textures are on the GPU before the first frame, so a
    /// measured frame leaves this where it was.
    /// </summary>
    public long BytesTheUploadThreadAllocated => _renderer.BytesTheUploadThreadAllocated;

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
        Release(_app, _log, _renderer, _target, _field);
    }

    // The renderer of the scene: room for every sprite a frame draws, the art's among them, and the art
    // source the loads read their files through, or none in the scene without art.
    private static Renderer RendererOf(App app, int sprites, JsonLinesLog log, ArtSource? art) =>
        new(
            app,
            new RendererSettings(
                RendererSettings.DefaultFramesInFlight, sprites, RendererSettings.DefaultUploadBytesPerFrame)
            {
                SamplesPerPixel = 1,
            },
            log,
            art);

    // In the reverse of the order they were made, and tolerant of what a half-built scene left unmade: the
    // textures and the target belong to the renderer's device, which belongs to the App.
    private static void Release(
        App app, JsonLinesLog? log, Renderer? renderer, OffscreenTarget? target, SpriteField field)
    {
        field.Dispose();
        target?.Dispose();
        renderer?.Dispose();
        log?.Dispose();
        app.Dispose();
    }

    // Empty frames until every texture's pixels are on the GPU: a sprite of a texture that is not ready is
    // skipped, so without this the measured frames would draw less and less of the scene (progress.md, T7).
    private static void CarryTheTexturesToTheGpu(Renderer renderer, OffscreenTarget target, SpriteField field)
    {
        while (!field.Ready)
        {
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.EndFrame();
        }
    }
}
