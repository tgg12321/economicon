// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;

namespace TestMod.Presentation;

/// <summary>
/// The stand-in presentation mod's shopfront: two pictures side by side, each named by its content ID and
/// drawn from whatever pack the load order resolves that ID to. The sign is the base game's picture, which a
/// data pack later in the order replaces by shipping a file of its own for the same ID; the banner is a
/// picture only this mod ships. Nothing here reads a file: the mod names art and the engine's public render
/// API finds it, which is the path the engine's own code takes.
/// </summary>
public sealed class WidgetShopfront : IDisposable
{
    /// <summary>The side of each of the shopfront's two squares, and of the pictures it expects, in pixels.</summary>
    public const int SignSide = 8;

    /// <summary>How wide the shopfront is, in pixels: the sign and the banner beside it.</summary>
    public const int Width = SignSide * 2;

    /// <summary>How tall the shopfront is, in pixels.</summary>
    public const int Height = SignSide;

    private readonly Renderer _renderer;
    private readonly OffscreenTarget _front;
    private readonly ArtTexture _sign;
    private readonly ArtTexture _banner;

    /// <summary>
    /// Puts up the shopfront on the GPU device <paramref name="app"/> owns, with its pictures coming out of
    /// <paramref name="packs"/>: the packs a load has, in load order, so the last one holding a picture for
    /// an ID is the one drawn.
    /// </summary>
    public WidgetShopfront(App app, JsonLinesLog log, ContentLookup packs)
    {
        _renderer = new Renderer(
            app,
            new RendererSettings(FramesInFlight: 1, SpritesPerFrame: 2, RendererSettings.DefaultUploadBytesPerFrame),
            log,
            new PackArt(packs).Open);
        _front = _renderer.CreateOffscreenTarget(Width, Height);
        _sign = _renderer.LoadTexture(Sign);
        _banner = _renderer.LoadTexture(Banner);
    }

    /// <summary>The base game's sign, which a pack later in the load order may ship its own picture for.</summary>
    public static NamespacedId Sign => new("base:widget-sign");

    /// <summary>The mod's own banner, which no other pack has a picture for.</summary>
    public static NamespacedId Banner => new("testmod:widget-banner");

    /// <summary>What the shopfront is painted over where no picture has reached the GPU yet.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>
    /// Paints the shopfront and reads its pixels back. A picture still on its way to the GPU leaves its
    /// square empty, which the report it returns counts as a skipped sprite.
    /// </summary>
    public FrameReport Paint(Span<byte> pixels)
    {
        _renderer.BeginFrame(_front, Background, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(Width, Height));
        Draw(_sign, left: 0);
        Draw(_banner, left: SignSide);
        var report = _renderer.EndFrame();
        _front.ReadPixels(pixels);
        return report;
    }

    /// <summary>Takes the shopfront down.</summary>
    public void Dispose()
    {
        _front.Dispose();
        _renderer.Dispose();
    }

    // The picture's own colours and nothing else: a tint that multiplies every channel by one.
    private static Rgba Opaque => new(255, 255, 255, 255);

    private void Draw(ArtTexture art, int left) =>
        _renderer.DrawSprite(
            RenderPass.Scene,
            art,
            new Material(TextureFilter.Nearest),
            new Sprite(
                new Vector2(left, 0),
                new Vector2(SignSide, SignSide),
                new TexelRect(0, 0, SignSide, SignSide),
                Opaque));
}
