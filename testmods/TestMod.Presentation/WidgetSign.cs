// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;

namespace TestMod.Presentation;

/// <summary>
/// The stand-in for a presentation mod (design principle 3): the sign a widget workshop hangs out, painted in
/// the grade it is selling. It reaches the renderer through the engine's public API alone, so a feature the
/// engine's own code can draw but a mod cannot does not exist.
/// </summary>
public sealed class WidgetSign : IDisposable
{
    /// <summary>How wide the sign is, in pixels: one square for the grade and the rest left empty.</summary>
    public const int Width = 16;

    /// <summary>How tall the sign is, in pixels, which is also the grade square's side.</summary>
    public const int Height = 8;

    /// <summary>The mod's own picture: one opaque pixel for each grade it sells, in grade order.</summary>
    public static ReadOnlySpan<byte> GradePixels => [0, 112, 224, 255, 224, 160, 32, 255];

    private readonly Renderer _renderer;
    private readonly OffscreenTarget _sign;
    private readonly Texture _grades;

    /// <summary>Hangs the sign on the GPU device <paramref name="app"/> owns.</summary>
    public WidgetSign(App app, JsonLinesLog log)
    {
        // The engine numbers a game or mod tunes, passed in rather than read from a constant inside the
        // renderer (goal.md *Moddability*). A sign is tiny and painted on demand, so it wants the shortest
        // path to its pixels: one frame in flight and room for the one sprite it draws. The renderer's own
        // smallest per-frame upload share already carries the sign's whole picture in one frame.
        _renderer = new Renderer(
            app,
            new RendererSettings(FramesInFlight: 1, SpritesPerFrame: 1, RendererSettings.DefaultUploadBytesPerFrame),
            log);
        _sign = _renderer.CreateOffscreenTarget(Width, Height);
        _grades = _renderer.CreateTexture(GradePixels.Length / OffscreenTarget.BytesPerPixel, 1, GradePixels.ToArray());
    }

    /// <summary>What the sign is painted over where no grade square is drawn.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>
    /// Paints the sign in one grade and reads its pixels back. Until the grades' picture has reached the GPU
    /// the square is skipped, which the report it returns says.
    /// </summary>
    public FrameReport Paint(int grade, Span<byte> pixels)
    {
        _renderer.BeginFrame(_sign, Background, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(Width, Height));
        _renderer.DrawSprite(
            RenderPass.Scene,
            _grades,
            new Material(TextureFilter.Nearest),
            new Sprite(Vector2.Zero, new Vector2(Height, Height), new TexelRect(grade, 0, 1, 1), Opaque));
        var report = _renderer.EndFrame();
        _sign.ReadPixels(pixels);
        return report;
    }

    /// <summary>Takes the sign down.</summary>
    public void Dispose()
    {
        _grades.Dispose();
        _sign.Dispose();
        _renderer.Dispose();
    }

    // The grade's own colour and nothing else: a tint that multiplies every channel by one.
    private static Rgba Opaque => new(255, 255, 255, 255);
}
