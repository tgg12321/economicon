// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Content;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    private static readonly Rgba Opaque = new(255, 255, 255, 255);
    private static readonly Rgba Red = new(255, 0, 0, 255);
    private static readonly Rgba Green = new(0, 255, 0, 255);
    private static readonly Rgba Navy = new(0, 0, 255, 255);

    private static MeshMaterial Prepare(PackSet packs, Renderer renderer)
    {
        var materials = new PackMaterials();
        var load = Load(packs, materials, renderer);
        Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
        materials.Prepare(renderer);
        Assert.That(materials.TryResolve(Surface, out var material), Is.True);
        return material;
    }

    private static void Upload(Renderer renderer, OffscreenTarget target, Mesh mesh)
    {
        Vector3[] points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Uploads.FinishMesh(renderer, mesh,
            () => mesh.UpdateAsync(points, new Vector3[4], new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 }),
            () =>
            {
                renderer.BeginFrame(target, default, 1);
                return renderer.EndFrame();
            }, vertices: 144, indices: 24, skipped: 0);
    }

    private static byte[] Read(OffscreenTarget target)
    {
        var pixels = new byte[target.Width * target.Height * 4];
        target.ReadPixels(pixels);
        return pixels;
    }

    private static Rgba Pixel(OffscreenTarget target, int x, int y)
    {
        var pixels = Read(target);
        var i = (y * target.Width + x) * 4;
        return new Rgba(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
    }

    [Test]
    public void Mesh_PackOverrideAndEngineMaterialProduceIdenticalPixels()
    {
        using var packs = Open(Shader(), $$"""{"colours":[{{Blue}}]}""");
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        using var target = renderer.CreateOffscreenTarget(24, 16);
        using var mesh = renderer.CreateMesh(4, 6);
        Upload(renderer, target, mesh);
        var material = Prepare(packs, renderer);
        var original = Picture(new MeshMaterial(Navy));
        Assert.That(Pixel(target, 12, 8), Is.EqualTo(Navy));
        Assert.That(Picture(material), Is.EqualTo(original));
        Assert.That(Picture(new MeshMaterial(Navy)), Is.EqualTo(original));
        renderer.SetSamplesPerPixel(1);
        Assert.That(Picture(material), Is.EqualTo(Picture(new MeshMaterial(Navy))));
        renderer.SetSamplesPerPixel(4);
        Assert.That(Picture(material), Is.EqualTo(original));

        byte[] Picture(MeshMaterial paint)
        {
            renderer.BeginFrame(target, Green, 1);
            renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 5));
            renderer.DrawMesh(mesh, paint, Matrix4x4.CreateTranslation(0, 0, .25f), Opaque);
            renderer.DrawMesh(mesh, new MeshMaterial(Red), Matrix4x4.CreateTranslation(.5f, 0, .75f), Opaque);
            renderer.EndFrame();
            return Read(target);
        }
    }

    [Test]
    public void Mesh_ChangingValuesBetweenDrawsPreservesSortOrderAndBothViews()
    {
        using var packs = Open(Shader());
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        using var left = renderer.CreateOffscreenTarget(16, 8);
        using var right = renderer.CreateOffscreenTarget(8, 8);
        using var mesh = renderer.CreateMesh(4, 6);
        Upload(renderer, left, mesh);
        var material = Prepare(packs, renderer);
        var values = material.Parameters!;
        Assert.Throws<ArgumentException>(() => values.SetNumber("paint", 1));
        Assert.Throws<ArgumentException>(() => values.SetColour("missing", Green));
        Assert.Throws<ArgumentOutOfRangeException>(() => values.SetNumber("power", float.NaN));

        Draw();
        Assert.That(Pixel(left, 4, 4), Is.EqualTo(Red));
        Assert.That(Pixel(left, 12, 4), Is.EqualTo(Green));
        Assert.That(Pixel(right, 4, 4), Is.EqualTo(Green));
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 16; frame++)
        {
            Draw();
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);

        void Draw()
        {
            renderer.BeginFrame(left, default, 1);
            renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.UnitX, 4));
            values.SetNumber("power", .5f);
            values.SetColour("paint", Red);
            renderer.DrawMesh(mesh, material, Matrix4x4.Identity, Opaque, 1);
            values.SetColour("paint", Green);
            renderer.DrawMesh(mesh, material, Matrix4x4.CreateTranslation(2, 0, 0), Opaque);
            renderer.DrawMesh(mesh, new MeshMaterial(Navy), Matrix4x4.Identity, Opaque, -1);
            renderer.EndFrame();
            renderer.BeginFrame(right, default, 1);
            renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(new Vector2(2, 0), 4));
            renderer.DrawMesh(mesh, material, Matrix4x4.CreateTranslation(2, 0, 0), Opaque);
            renderer.EndFrame();
        }
    }

    [Test]
    public void Parameters_PackNumbersOccupyOnePaddedRowEach()
    {
        using var packs = Open(Shader(), """{"numbers":[{"name":"power","value":0.25}]}""");
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        var values = Prepare(packs, renderer).Parameters!;
        var first = values.Values;
        values.SetNumber("power", -8);
        var next = values.Values;
        Assert.That(first.Values[0], Is.EqualTo(Vector4.One));
        Assert.That(first.Values[8], Is.EqualTo(new Vector4(.25f, 0, 0, 0)));
        Assert.That(next.Values[8], Is.EqualTo(new Vector4(-8, 0, 0, 0)));
    }

    [Test]
    public void Mesh_DefaultPackTextureAndChangedTextureAreSampled()
    {
        CopyStages("MeshTextured");
        var defaults = $$"""{"colours":[{{White}}],"textures":[{"name":"mask","value":"base:mask"}]}""";
        var path = Path.Combine(_folder, "art", "base");
        Directory.CreateDirectory(path);
        using (var png = File.Create(Path.Combine(path, "mask.png")))
        {
            new PngEncoder().WriteRgba(png, 1, 1, [255, 0, 0, 255]);
        }

        using var packs = Open(Shader(), mod: "\"replace\":" + Shader(defaults, "MeshTextured"));
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log, new PackArt(packs.Lookup).Open);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        using var mesh = renderer.CreateMesh(4, 6);
        Upload(renderer, target, mesh);
        var materials = new PackMaterials();
        var load = Load(packs, materials, renderer);
        Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
        materials.Prepare(renderer);
        renderer.WaitForEveryTexture();
        Assert.That(materials.TryResolve(Surface, out _), Is.False);
        using var green = renderer.CreateTexture(1, 1, new byte[] { 0, 255, 0, 255 });
        Uploads.Finish(renderer, target, green, renderer.LoadTexture(new NamespacedId("base:mask")).Loaded!);
        Assert.That(materials.TryResolve(Surface, out var material), Is.True);
        Assert.That(Draw(), Is.EqualTo(Red));
        material.Parameters!.SetTexture("mask", green);
        Assert.That(Draw(), Is.EqualTo(Green));

        Rgba Draw()
        {
            renderer.BeginFrame(target, default, 1);
            renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 4));
            renderer.DrawMesh(mesh, material, Matrix4x4.Identity, Opaque);
            renderer.EndFrame();
            return Pixel(target, 4, 4);
        }
    }
}
