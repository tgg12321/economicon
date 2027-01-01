// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Content;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

/// <summary>A renderer that reads a pack's art, one square mesh and a picture to draw them into.</summary>
internal sealed class PackStage : IDisposable
{
    private readonly App _app = new();
    private readonly JsonLinesLog _log = new(Stream.Null, 0, LogLevel.Information);

    internal PackStage(PackSet packs, int width = 32, int height = 32, int meshes = 64, int sprites = 4)
    {
        Renderer = new Renderer(
            _app, new RendererSettings(2, sprites, 1 << 20) { MeshInstancesPerFrame = meshes }, _log, new PackArt(packs.Lookup).Open);
        Target = Renderer.CreateOffscreenTarget(width, height);
        Square = Renderer.CreateMesh(4, 6);
        Vector3[] points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Vector2[] uvs = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
        Square.UpdateAsync(points, Enumerable.Repeat(-Vector3.UnitZ, 4).ToArray(), uvs, new uint[] { 0, 1, 2, 0, 2, 3 }).GetAwaiter().GetResult();
        RunUntil(() => Square.IsReady);
    }

    internal static Rgba White => new(255, 255, 255, 255);

    internal Renderer Renderer { get; }

    internal OffscreenTarget Target { get; }

    internal Mesh Square { get; }

    internal string? Backend => _app.GpuBackend;

    internal string? Device => _app.GpuDevice;

    internal void RunUntil(Func<bool> ready)
    {
        for (var frame = 0; frame < 256 && !ready(); frame++)
        {
            Renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10));
            Renderer.BeginFrame(Target, default, 1);
            Renderer.EndFrame();
            Renderer.WaitForSubmittedFrames();
        }

        Assert.That(ready(), Is.True, "what the test draws with never reached the GPU");
    }

    /// <summary>Starts a frame whose world is the picture, from -1 to 1 both ways.</summary>
    internal void Begin(OffscreenTarget? target = null, Rgba clear = default)
    {
        target ??= Target;
        Renderer.BeginFrame(target, clear, 1);
        Renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, target.Width / 2f));
    }

    internal void Draw(MeshMaterial material, float depth = 0.5f, float size = 1, Rgba? tint = null, int key = 0) =>
        Renderer.DrawMesh(
            Square, material, Matrix4x4.CreateScale(size, size, 1) * Matrix4x4.CreateTranslation(0, 0, depth), tint ?? White, key);

    internal byte[] Read(OffscreenTarget? target = null)
    {
        target ??= Target;
        var pixels = new byte[target.Width * target.Height * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);
        return pixels;
    }

    internal Rgba Pixel(int x, int y, OffscreenTarget? target = null)
    {
        var at = ((y * (target ?? Target).Width) + x) * OffscreenTarget.BytesPerPixel;
        var pixels = Read(target);
        return new Rgba(pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
    }

    public void Dispose()
    {
        Renderer.Dispose();
        Square.Dispose();
        Target.Dispose();
        _log.Dispose();
        _app.Dispose();
    }
}
