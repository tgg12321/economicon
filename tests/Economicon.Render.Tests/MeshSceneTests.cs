// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

[NonParallelizable]
public class MeshSceneTests
{
    [Test]
    public void MixedScene_OrdersInstancesAndClearsDepth()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        using var target = renderer.CreateOffscreenTarget(64, 16);
        using var mesh = renderer.CreateMesh(4, 6);
        var red = new Rgba(255, 0, 0, 255);
        var blue = new Rgba(0, 0, 255, 255);
        var white = new Rgba(255, 255, 255, 255);
        var pixels = new byte[64 * 16 * 4];
        Vector3[] points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        mesh.UpdateAsync(points, new Vector3[4], new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 }).GetAwaiter().GetResult();
        Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
        Begin();
        Draw(0, 0, red);
        var upload = renderer.EndFrame();
        renderer.WaitForSubmittedFrames();
        using var json = JsonDocument.Parse(upload.ToJson());
        foreach (var item in new[] { json.RootElement, json.RootElement.GetProperty("passes")[1] })
        {
            Assert.That(item.GetProperty("meshInstancesSkipped").GetInt32(), Is.EqualTo(1));
            Assert.That(item.GetProperty("meshUploadedBytes").GetInt32(), Is.EqualTo(152));
            Assert.That(item.GetProperty("meshesPending").GetInt32(), Is.EqualTo(1));
        }

        var report = Bulk();
        Assert.That(report.MeshInstancesDrawn, Is.EqualTo(32));
        Assert.That(report.MeshDrawCalls, Is.EqualTo(1));
        Assert.That(report.MeshBatches, Is.EqualTo(1));
        Assert.That(report.MeshesPending, Is.Zero);
        using var bulkJson = JsonDocument.Parse(report.ToJson());
        foreach (var item in new[] { bulkJson.RootElement, bulkJson.RootElement.GetProperty("passes")[1] })
        {
            Assert.That(item.GetProperty("meshInstancesDrawn").GetInt32(), Is.EqualTo(32));
            Assert.That(item.GetProperty("meshDrawCalls").GetInt32(), Is.EqualTo(1));
            Assert.That(item.GetProperty("meshBatches").GetInt32(), Is.EqualTo(1));
            Assert.That(item.GetProperty("meshUploadedBytes").GetInt32(), Is.Zero);
            Assert.That(item.GetProperty("meshInstancesSkipped").GetInt32(), Is.Zero);
        }

        Check(0, red);
        Check(1, blue);
        Check(31, blue);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 16; i++)
        {
            Bulk();
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.That(bytes, Is.Zero);

        Begin();
        Draw(0, .1f, red);
        Draw(1, .9f, blue);
        Draw(0, .9f, blue);
        Draw(1, .1f, red);
        Draw(2, .9f, white, material: blue);
        Draw(3, .9f, white, material: red);
        Assert.That(renderer.EndFrame().DrawCalls, Is.EqualTo(3));
        Check(0, red);
        Check(1, red);
        Check(2, blue);
        Check(3, red);
        Begin();
        Draw(0, .9f, blue);
        renderer.EndFrame();
        Check(0, blue);

        using var texture = renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
        Uploads.Finish(renderer, target, texture);
        Begin();
        Draw(0, .2f, red);
        Draw(1, .8f, red);
        Draw(2, .5f, red, 1);
        SpriteAt(0);
        SpriteAt(1);
        SpriteAt(2);
        Draw(3, .9f, blue, -1);
        Draw(3, .1f, new Rgba(128, 0, 0, 128));
        Draw(4, .1f, new Rgba(128, 0, 0, 128));
        Draw(4, .8f, blue);
        var mixed = renderer.EndFrame();
        Assert.That(mixed.SpritesDrawn, Is.EqualTo(3));
        Check(0, red);
        Check(1, blue);
        Check(2, red);
        Check(3, new Rgba(128, 0, 127, 255));
        Check(4, blue);

        void SpriteAt(int x) => renderer.DrawSprite(RenderPass.Scene, texture, default,
            new Sprite(new Vector2(x, -.5f), Vector2.One, new TexelRect(0, 0, 1, 1), blue));

        void Begin()
        {
            renderer.BeginFrame(target, default, 1);
            renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(new Vector2(16, 0), 2));
        }

        void Draw(int x, float depth, Rgba tint, int sort = 0, Rgba? material = null) =>
            renderer.DrawMesh(mesh, new MeshMaterial(material ?? white),
                Matrix4x4.CreateScale(.5f) * Matrix4x4.CreateTranslation(x + .5f, 0, depth), tint, sort);

        FrameReport Bulk()
        {
            Begin();
            for (var i = 0; i < 32; i++)
            {
                Draw(i, .5f, i % 2 == 0 ? red : blue);
            }

            return renderer.EndFrame();
        }

        void Check(int x, Rgba expected)
        {
            target.ReadPixels(pixels);
            var i = (8 * 64 + 2 * x) * 4;
            Assert.That(new Rgba(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]), Is.EqualTo(expected));
        }
    }

    [Test]
    public void ShaderListing_ResolvesEachTypedParameter()
    {
        var shaders = new EngineShaders();
        using var json = JsonDocument.Parse(shaders.ToJson());
        var ids = new List<string>();
        foreach (var entry in json.RootElement.EnumerateArray())
        {
            var id = new NamespacedId(entry.GetProperty("id").GetString()!);
            ids.Add(id.ToString());
            var shader = shaders.Resolve(id)!;
            Assert.That(shader.Id, Is.EqualTo(id));
            var parameters = entry.GetProperty("parameters");
            Assert.That(parameters.EnumerateObject().Count(), Is.EqualTo(shader.Parameters.Count));
            foreach (var pair in shader.Parameters)
            {
                Assert.That(parameters.GetProperty(pair.Key).GetString(), Is.EqualTo(pair.Value.ToString()));
            }

            Assert.That(shader.Parameters["colour"], Is.EqualTo(ShaderParameter.Colour));
            if (id != shaders.Sprite)
            {
                Assert.That(shader.Parameters["opacity"], Is.EqualTo(ShaderParameter.Number));
            }

            if (id != shaders.Mesh)
            {
                Assert.That(shader.Parameters["texture"], Is.EqualTo(ShaderParameter.Texture));
            }

            Assert.That(shader.Parameters.Count, Is.EqualTo(id == shaders.TexturedMesh ? 3 : 2));
        }

        string[] expected = ["engine:sprite", "engine:mesh", "engine:mesh-textured"];
        Assert.That(ids, Is.EquivalentTo(expected));
        Assert.That(shaders.Resolve(new NamespacedId("other:sprite")), Is.Null);
    }

    [TestCase(float.NaN)]
    [TestCase(-.01f)]
    [TestCase(1.01f)]
    public void PreparedMesh_RequiresUnitOpacity(float value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new MeshMaterial(default, null, value));

    [Test]
    public void PreparedMesh_SamplesUvsAndSeparatesMaterials()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        using var target = renderer.CreateOffscreenTarget(24, 8);
        using var mesh = renderer.CreateMesh(4, 6);
        using var stripes = renderer.CreateTexture(2, 1, new byte[] { 255, 0, 0, 255, 0, 255, 0, 255 });
        using var white = renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
        Uploads.Finish(renderer, target, stripes, white);
        Vector3[] points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Vector2[] uv = [Vector2.Zero, Vector2.UnitX, Vector2.One, Vector2.UnitY];
        mesh.UpdateAsync(points, new Vector3[4], uv, new uint[] { 0, 1, 2, 0, 2, 3 }).GetAwaiter().GetResult();
        Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
        var colour = new Rgba(128, 255, 255, 255);
        var tint = new Rgba(255, 128, 255, 255);
        var shaders = new EngineShaders();
        MeshMaterial[] materials = [new(colour, stripes, 1), new(colour, white, 1), new(colour, white, 128f / 255)];
        Assert.That(shaders.ForMesh(materials[0]).Id, Is.EqualTo(shaders.TexturedMesh));
        Assert.That(shaders.ForMesh(new MeshMaterial(colour)).Id, Is.EqualTo(shaders.Mesh));
        Draw();
        renderer.WaitForSubmittedFrames();
        Assert.That(Draw().MeshDrawCalls, Is.EqualTo(3));
        var pixels = new byte[24 * 8 * 4];
        target.ReadPixels(pixels);
        Check(3, new Rgba(128, 0, 0, 255));
        Check(4, new Rgba(0, 128, 0, 255));
        Check(12, new Rgba(128, 128, 255, 255));
        Check(20, new Rgba(64, 64, 128, 128));
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 16; frame++)
        {
            Draw();
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.That(bytes, Is.Zero);

        FrameReport Draw()
        {
            renderer.BeginFrame(target, default, 1);
            renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(new Vector2(2, 0), 4));
            for (var i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                _ = shaders.ForMesh(material);
                renderer.DrawMesh(mesh, material, Matrix4x4.CreateTranslation(2 * i, 0, .5f), tint);
            }

            return renderer.EndFrame();
        }

        void Check(int x, Rgba expected)
        {
            var i = (4 * 24 + x) * 4;
            Assert.That(new Rgba(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]), Is.EqualTo(expected));
        }
    }
}
