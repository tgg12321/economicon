// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Cli.Tests;
using Mercator.Content;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod.Presentation;

namespace Mercator.Cli.Rendering.Tests;

[NonParallelizable]
public class PackMaterialTests : PackMaterialFixture
{
    [TestCase(true)]
    [TestCase(false)]
    public void PackTexture_NeverBlocksFrames(bool valid)
    {
        WriteArt(valid);
        using var packs = Open("""
            {"shader":"engine:mesh-textured","colour":[255,255,255,255],"opacity":1,"texture":"paint:red"}
            """, """
            {"colour":[128,255,255,255]}
            """);
        RunFrames(valid, packs);
    }

    [Test]
    public void ModPosts_ChangeShapeAndUseBothPackMaterials()
    {
        WriteArt(valid: true);
        using var packs = Open(
            """{"shader":"engine:mesh","colour":[255,255,255,255],"opacity":1}""",
            """{"colour":[10,80,200,255]}""",
            """{"shader":"engine:mesh-textured","colour":[180,255,255,255],"opacity":1,"texture":"paint:red"}""");
        var art = new PackArt(packs.Lookup);
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log, art.Open);
        using var target = renderer.CreateOffscreenTarget(16, 8);
        using var posts = new FencePosts(renderer);
        var materials = new PackMaterials();
        Task.Run(() =>
        {
            var load = Load(packs, materials);
            Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
            materials.Prepare(renderer);
        }).GetAwaiter().GetResult();
        renderer.WaitForEveryTexture();
        var pixels = new byte[16 * 8 * 4];
        CheckPosts(1, "paint:brick", "engine:mesh", [10, 80, 200, 255]);
        CheckPosts(4, "mod:painted", "engine:mesh-textured", [180, 0, 0, 255]);

        void CheckPosts(int halfHeight, string id, string shader, byte[] colour)
        {
            posts.ResizeAsync(halfHeight).GetAwaiter().GetResult();
            var key = new NamespacedId(id);
            Assert.That(SpinWait.SpinUntil(() =>
            {
                renderer.BeginFrame(target, default, 1);
                renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 1));
                if (!posts.IsPending && materials.TryResolve(key, out var material))
                {
                    posts.Draw(renderer, material);
                }

                var report = renderer.EndFrame();
                return report.MeshInstancesDrawn == 2 && report.MeshDrawCalls == 1;
            }, TimeSpan.FromSeconds(60)), Is.True);
            Assert.That(posts.Shader.Id, Is.EqualTo(new NamespacedId(shader)));
            target.ReadPixels(pixels);
            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 16; x++)
                {
                    var inside = x % 8 is 3 or 4 && y >= 4 - halfHeight && y < 4 + halfHeight;
                    var expected = inside ? colour : new byte[4];
                    Assert.That(pixels.AsSpan((y * 16 + x) * 4, 4).ToArray(), Is.EqualTo(expected), $"({x}, {y})");
                }
            }
        }
    }

    // A data mod names the lit shader as it names any other, and what the table resolves is a lit material:
    // the engine then shades it from the scene's own light rather than drawing it flat.
    [Test]
    public void LitMaterialDef_ResolvesToALitMaterialOfTheLitShader()
    {
        using var packs = Open("""{"shader":"engine:mesh-lit","colour":[255,255,255,255],"opacity":1}""");
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        var materials = new PackMaterials();
        var load = Load(packs, materials);
        Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
        materials.Prepare(renderer);

        Assert.That(materials.TryResolve(new NamespacedId("paint:brick"), out var material), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(material.IsLit, Is.True);
            Assert.That(
                new EngineShaders().ForMesh(material).Id, Is.EqualTo(new NamespacedId("engine:mesh-lit")));
        });
    }

    private void WriteArt(bool valid)
    {
        var path = Path.Combine(Folder, "art", "paint");
        Directory.CreateDirectory(path);
        using (var png = File.Create(Path.Combine(path, "red.png")))
        {
            if (valid)
            {
                new PngEncoder().WriteRgba(png, 1, 1, [255, 0, 0, 255]);
            }
        }
    }

    private static void RunFrames(bool valid, PackSet packs)
    {
        var art = new PackArt(packs.Lookup);
        using var release = new ManualResetEventSlim();
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log, Read);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        using var mesh = renderer.CreateMesh(4, 6);
        Vector3[] points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        mesh.UpdateAsync(points, new Vector3[4], new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 })
            .GetAwaiter().GetResult();
        var materials = new PackMaterials();
        var id = new NamespacedId("paint:brick");
        try
        {
            Task.Run(() =>
            {
                var load = Load(packs, materials);
                Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
                materials.Prepare(renderer);
            }).GetAwaiter().GetResult();
            Assert.That(materials.TryResolve(id, out _), Is.False);
            Assert.That(Draw().MeshDrawCalls, Is.Zero);
            Assert.That(Draw().MeshDrawCalls, Is.Zero);
        }
        finally
        {
            release.Set();
        }

        renderer.WaitForEveryTexture();
        if (!valid)
        {
            var failure = materials.Failure(id);
            Assert.That(failure, Is.TypeOf<ContentException>());
            var error = ((ContentException)failure!).Error;
            Assert.That(error.Where.Pack, Is.EqualTo("paint"));
            Assert.That(error.Where.Path, Is.EqualTo("art/paint/red.png"));
            Assert.That(SpinWait.SpinUntil(() =>
            {
                Assert.That(Draw().MeshDrawCalls, Is.Zero);
                return mesh.IsReady;
            }, TimeSpan.FromSeconds(60)), Is.True);
            return;
        }

        Assert.That(materials.TryResolve(id, out _), Is.False);
        Assert.That(SpinWait.SpinUntil(() => Draw().MeshDrawCalls == 1, TimeSpan.FromSeconds(60)), Is.True);
        var pixels = new byte[8 * 8 * 4];
        target.ReadPixels(pixels);
        Assert.That(pixels.Skip(144).Take(4), Is.EqualTo(new byte[] { 128, 0, 0, 255 }));
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 16; frame++)
        {
            Draw();
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.That(bytes, Is.Zero);

        ArtFile Read(NamespacedId texture)
        {
            if (!release.Wait(TimeSpan.FromSeconds(30)))
            {
                throw new TimeoutException();
            }

            return art.Open(texture);
        }

        FrameReport Draw()
        {
            renderer.BeginFrame(target, default, 1);
            if (materials.TryResolve(id, out var material))
            {
                renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 4));
                renderer.DrawMesh(mesh, material, Matrix4x4.CreateTranslation(0, 0, .5f), new Rgba(255, 255, 255, 255));
            }

            return renderer.EndFrame();
        }
    }
}
