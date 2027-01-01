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

    [TestCase("""{"opacity":1}""", 1f)]
    [TestCase("""{"glow":{"strength":6.5}}""", 6.5f)]
    public void Glow_OfAMaterialDef_IsOneUntilAModPatchesIt(string patch, float expected)
    {
        using var packs = Open("""{"shader":"engine:mesh","colour":[255,90,20,255],"opacity":1}""", patch);
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        var materials = new PackMaterials();
        var load = Load(packs, materials);
        Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
        materials.Prepare(renderer);

        Assert.That(materials.TryResolve(new NamespacedId("paint:brick"), out var material), Is.True);
        Assert.That(material.Glow, Is.EqualTo(expected));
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

    /// <summary>
    /// What a data mod does to a lit surface: the pack ships the material, the mod ships a patch of its
    /// colour, and nothing but pack data differs between the two pictures the same scene draws
    /// (work/lit-planets/goal.md, *Moddability*). The surface is turned away from the sun, so what reaches
    /// the picture is the material's colour under the ambient light alone: a draw that had resolved an
    /// unlit material would show the colour in full instead.
    /// </summary>
    [Test]
    public void LitMaterial_PatchedByAModPack_DrawsTheColourTheModPatchedIn()
    {
        var shipped = LitSurfaceDrawnFrom(patch: null);
        var patched = LitSurfaceDrawnFrom("""{"colour":[32,96,224,255]}""");

        Assert.Multiple(() =>
        {
            AssertTheSurfaceIs(shipped, ShippedColour, "the colour the pack ships");
            AssertTheSurfaceIs(patched, PatchedColour, "the colour the mod patches in");
        });
    }

    // The colour the pack's own lit material carries, and the one a mod pack patches over it.
    private static Rgba ShippedColour => new(224, 96, 32, 255);

    private static Rgba PatchedColour => new(32, 96, 224, 255);

    // The ambient light the turned-away surface is left with, as a fraction of a channel.
    private const float Ambient = 64f / 255f;

    // The GPU computes the shading, so a channel may land either side of a half (work/lit-planets, T4).
    private const int Tolerance = 1;

    private static void AssertTheSurfaceIs(byte[] pixel, Rgba colour, string because) =>
        Assert.That(
            pixel,
            Is.EqualTo(new[] { Shaded(colour.Red), Shaded(colour.Green), Shaded(colour.Blue), colour.Alpha })
                .Within(Tolerance),
            because);

    private static byte Shaded(byte channel) => (byte)(channel * Ambient);

    /// <summary>
    /// Draws one lit surface whose material is the pack's, with <paramref name="patch"/> as a mod pack's
    /// change to it, and hands back the pixel at the middle of it.
    /// </summary>
    private byte[] LitSurfaceDrawnFrom(string? patch)
    {
        using var packs = Open(
            """{"shader":"engine:mesh-lit","colour":[224,96,32,255],"opacity":1}""", patch);
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        using var target = renderer.CreateOffscreenTarget(SurfaceSide, SurfaceSide);
        using var facing = renderer.CreateMesh(4, 6);
        Vector3[] corners = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Vector3[] normals = [.. Enumerable.Repeat(new Vector3(0, 0, -1), 4)];
        facing.UpdateAsync(corners, normals, new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 })
            .GetAwaiter().GetResult();
        var materials = new PackMaterials();
        var load = Load(packs, materials);
        Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
        materials.Prepare(renderer);
        Assert.That(materials.TryResolve(new NamespacedId("paint:brick"), out var material), Is.True);
        Assert.That(material.IsLit, Is.True, "the pack's material is not a lit one");

        Assert.That(
            SpinWait.SpinUntil(() => DrawTheSurface(renderer, target, facing, material) == 1,
                TimeSpan.FromSeconds(60)),
            Is.True,
            "the surface never reached the GPU");

        var pixels = new byte[SurfaceSide * SurfaceSide * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);
        return [.. pixels.Skip(((SurfaceSide / 2 * SurfaceSide) + (SurfaceSide / 2)) * OffscreenTarget.BytesPerPixel).Take(OffscreenTarget.BytesPerPixel)];
    }

    private const int SurfaceSide = 8;

    // The sun on the far side of the surface, whose normals point back at the camera: nothing of it reaches
    // the surface, which is left with the ambient light alone.
    private static int DrawTheSurface(Renderer renderer, OffscreenTarget target, Mesh facing, MeshMaterial material)
    {
        var white = new Rgba(255, 255, 255, 255);
        renderer.BeginFrame(target, default, 1);
        renderer.UseCamera(
            RenderPass.Scene,
            new PerspectiveCamera(new Vector3(0, 0, -4), Vector3.Zero, Vector3.UnitY, float.Pi / 2f, 0.2f, 100f));
        renderer.UseLight(
            RenderPass.Scene, new SceneLight(new Vector3(0, 0, 1), white, new Rgba(64, 64, 64, 255)));
        renderer.DrawMesh(facing, material, Matrix4x4.CreateScale(5f), white);
        return renderer.EndFrame().MeshDrawCalls;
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
