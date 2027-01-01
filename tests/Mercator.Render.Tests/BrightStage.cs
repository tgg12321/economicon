// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using NUnit.Framework;

namespace Mercator.Render.Tests;

/// <summary>A renderer and a square to draw flat rectangles of light with, placed in pixels.</summary>
internal sealed class BrightStage : IDisposable
{
    private const float Middle = 0.5f;

    private readonly Mesh _square;
    private readonly CellRecords _cells;

    internal BrightStage(App app, JsonLinesLog log, SceneColour.Offered? offered = null, int sprites = 64)
    {
        Renderer = new Renderer(app, new RendererSettings(2, sprites, 65536), log, art: null, offered: null, offered);
        _square = Renderer.CreateMesh(4, 6, maxCells: 1);
        Vector3[] corners = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)];
        Vector3[] towardsTheViewer = [.. Enumerable.Repeat(new Vector3(0, 0, -1), 4)];
        _square.UpdateAsync(corners, towardsTheViewer, new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 }, new uint[4])
            .GetAwaiter().GetResult();
        _cells = Renderer.CreateCellRecords([new CellRecord(White, Height: 0, Glow: 1)]);
        using var target = Renderer.CreateOffscreenTarget(8, 8);
        for (var frame = 0; frame < 64 && !(_square.IsReady && _cells.IsReady); frame++)
        {
            Assert.That(Renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10)), Is.True);
            Renderer.BeginFrame(target, default, clears: 1);
            Renderer.EndFrame();
            Renderer.WaitForSubmittedFrames();
        }

        Assert.That(_square.IsReady && _cells.IsReady, Is.True, "the square never reached the GPU");
    }

    internal static Rgba White => new(255, 255, 255, 255);

    internal static Rgba Dark => new(10, 20, 30, 255);

    internal static BrightScene Look => new(
        Exposure: 1, BloomThreshold: 1, BloomStrength: 0.5f, BloomWidth: 0.2f);

    internal Renderer Renderer { get; }

    internal void Begin(OffscreenTarget target, Rgba clear)
    {
        Renderer.BeginFrame(target, clear, clears: 1);
        UseTheCameras(target.Width, target.Height);
    }

    internal void UseTheCameras(int width, int height)
    {
        var overPixels = OrthographicCamera.OverPixels(width, height);
        Renderer.UseCamera(RenderPass.Scene, overPixels);
        Renderer.UseCamera(RenderPass.Overlays, overPixels);
        Renderer.UseCamera(RenderPass.Ui, overPixels);
    }

    internal void Glowing(PixelBlock where, Rgba colour, float glow) =>
        Renderer.DrawMesh(_square, new MeshMaterial(colour) { Glow = glow }, Over(where), White);

    /// <summary>A lit square whose one cell gives out light of its own, in a scene that is otherwise unlit.</summary>
    internal void GlowingCell(PixelBlock where, Rgba colour, float glow)
    {
        Renderer.UseLight(RenderPass.Scene, new SceneLight(new Vector3(0, 0, 1), default, default));
        Renderer.DrawMesh(
            _square, MeshMaterial.Lit(colour, opacity: 1) with { Glow = glow }, Over(where), White, cells: _cells);
    }

    internal static byte[] Read(OffscreenTarget target)
    {
        var pixels = new byte[target.Width * target.Height * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);
        return pixels;
    }

    internal static void Save(OffscreenTarget target, string name)
    {
        using var writes = new PictureWrites();
        writes.Save(target, Path.Combine(AppContext.BaseDirectory, name));
        writes.WaitForEveryPicture();
    }

    public void Dispose()
    {
        _cells.Dispose();
        _square.Dispose();
        Renderer.Dispose();
    }

    private static Matrix4x4 Over(PixelBlock where) =>
        Matrix4x4.CreateScale(where.Width, where.Height, 1)
        * Matrix4x4.CreateTranslation(where.Left, where.Top, Middle);
}
