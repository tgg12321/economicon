// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;

namespace Mercator.UI.Rendering.Tests;

/// <summary>
/// A renderer that passes everything on to a real one and lets a test look at the world the moment a texture
/// write is handed over: what a page's own sender has done and what it has not done yet is visible nowhere
/// else, because it all happens inside one call on the sending thread.
/// </summary>
internal sealed class RendererWatchingWrites(IRenderer inner) : IRenderer
{
    /// <summary>Run on the sending thread just before each write reaches the renderer behind this one.</summary>
    internal Action? BeforeWritingATexture { get; set; }

    public void UseTime(float seconds) => inner.UseTime(seconds);

    public void DrawSky(MeshMaterial material) => inner.DrawSky(material);

    public void BeginView(in TexelRect view) => inner.BeginView(in view);

    public int SamplesPerPixel => inner.SamplesPerPixel;

    public void SetSamplesPerPixel(int samples) => inner.SetSamplesPerPixel(samples);

    public int MaxTargetSize => inner.MaxTargetSize;

    public Mesh CreateMesh(int maxVertices, int maxIndices, int maxCells = 0) =>
        inner.CreateMesh(maxVertices, maxIndices, maxCells);

    public CellRecords CreateCellRecords(ReadOnlySpan<CellRecord> records) => inner.CreateCellRecords(records);

    public void DrawMesh(
        Mesh mesh, MeshMaterial material, in Matrix4x4 transform, Rgba tint, int sortKey = 0,
        CellRecords? cells = null, CellRecords? blendedWith = null, float blend = 0f) =>
        inner.DrawMesh(mesh, material, in transform, tint, sortKey, cells, blendedWith, blend);

    public OffscreenTarget CreateOffscreenTarget(int width, int height) =>
        inner.CreateOffscreenTarget(width, height);

    public WindowTarget CreateWindowTarget(Window window) => inner.CreateWindowTarget(window);

    public Texture CreateTexture(int width, int height, ReadOnlyMemory<byte> pixels) =>
        inner.CreateTexture(width, height, pixels);

    public void WriteTexture(Texture texture, int firstRow, int rows, ReadOnlyMemory<byte> pixels)
    {
        BeforeWritingATexture?.Invoke();
        inner.WriteTexture(texture, firstRow, rows, pixels);
    }

    public ArtTexture LoadTexture(NamespacedId id) => inner.LoadTexture(id);

    public void BeginFrame(OffscreenTarget target, Rgba clearColour, int clears) =>
        inner.BeginFrame(target, clearColour, clears);

    public void BeginFrame(WindowTarget target, Rgba clearColour, int clears) =>
        inner.BeginFrame(target, clearColour, clears);

    public void UseCamera(RenderPass pass, in OrthographicCamera camera) => inner.UseCamera(pass, in camera);

    public void UseCamera(RenderPass pass, in PerspectiveCamera camera) => inner.UseCamera(pass, in camera);

    public void UseLight(RenderPass pass, in SceneLight light) => inner.UseLight(pass, in light);

    public void UseBrightScene(in BrightScene scene, ReadOnlySpan<TexelRect> views = default) =>
        inner.UseBrightScene(in scene, views);

    public void DrawSprite(RenderPass pass, Texture texture, Material material, in Sprite sprite) =>
        inner.DrawSprite(pass, texture, material, in sprite);

    public void DrawSprites(RenderPass pass, Texture texture, Material material, ReadOnlySpan<Sprite> sprites) =>
        inner.DrawSprites(pass, texture, material, sprites);

    public void DrawSprite(RenderPass pass, ArtTexture art, Material material, in Sprite sprite) =>
        inner.DrawSprite(pass, art, material, in sprite);

    public void ClipTo(RenderPass pass, in ClipRect clip) => inner.ClipTo(pass, in clip);

    public void DrawRectangle(RenderPass pass, Vector2 position, Vector2 size, Rgba tint, int sortKey = 0) =>
        inner.DrawRectangle(pass, position, size, tint, sortKey);

    public void DrawLine(RenderPass pass, ReadOnlySpan<Vector2> points, float width, Rgba tint, int sortKey = 0) =>
        inner.DrawLine(pass, points, width, tint, sortKey);

    public FrameReport EndFrame() => inner.EndFrame();
}
