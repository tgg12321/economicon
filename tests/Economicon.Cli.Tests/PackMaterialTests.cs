// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod.Presentation;

namespace Economicon.Cli.Tests;

[NonParallelizable]
public class PackMaterialTests
{
    private string _folder = string.Empty;

    [SetUp]
    public void CreatePack()
    {
        _folder = Directory.CreateTempSubdirectory("economicon-material-").FullName;
        Directory.CreateDirectory(Path.Combine(_folder, "defs"));
        File.WriteAllText(Path.Combine(_folder, PackManifest.FileName),
            """{"id":"paint","version":"1.0.0","gameVersions":"(,)"}""");
    }

    [TearDown]
    public void RemovePack() => Directory.Delete(_folder, recursive: true);

    [TestCase("""{ "shader":"engine:absent","colour":[1,2,3,255],"opacity":1 }""", "shader")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1,"shine":1 }""", "shine")]
    [TestCase("""{ "shader":"engine:mesh","colour":false,"opacity":1 }""", "colour")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255] }""", "opacity")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1.1 }""", "opacity")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,256],"opacity":1 }""", "colour")]
    [TestCase("""{ "shader":"engine:mesh-textured","colour":[1,2,3,255],"opacity":1 }""", "texture")]
    [TestCase("""{ "shader":"engine:mesh-textured","colour":[1,2,3,255],"opacity":1,"texture":"bad" }""", "texture")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1,"texture":"paint:a" }""", "texture")]
    public void InvalidMaterial_NamesItsSource(string fields, string parameter)
    {
        using var packs = Open(fields);
        var load = Load(packs, new PackMaterials());
        Assert.That(load.Ok, Is.False);
        var error = load.Errors.First();
        Assert.That(error.Ids, Is.EqualTo(new[] { "engine:material", "paint:brick", parameter }));
        Assert.That(error.Where.Pack, Is.EqualTo("paint"));
        Assert.That(error.Where.Path, Is.EqualTo("defs/material.json"));
        Assert.That(error.Where.Line, Is.EqualTo(2));
    }

    [TestCase("\"opacity\": -0.25", "opacity")]
    [TestCase("\"shader\": \"engine:mesh-textured\"", "texture")]
    public void InvalidPatch_NamesTheModField(string patch, string field)
    {
        using var packs = Open("""{"shader":"engine:mesh","colour":[1,2,3,255],"opacity":1}""", $$"""
            {
              {{patch}}
            }
            """);
        var error = Load(packs, new PackMaterials()).Errors.Single();
        Assert.That(error.Ids, Does.Contain("paint:brick").And.Contain(field));
        Assert.That(error.Where.Pack, Is.EqualTo("mod"));
        Assert.That(error.Where.Path, Is.EqualTo("defs/change.json"));
        Assert.That(error.Where.Line, Is.EqualTo(3));
    }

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
            }, TimeSpan.FromSeconds(10)), Is.True);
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

    private void WriteArt(bool valid)
    {
        var path = Path.Combine(_folder, "art", "paint");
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
            Assert.That(Draw().MeshDrawCalls, Is.Zero);
            return;
        }

        Assert.That(materials.TryResolve(id, out _), Is.False);
        Assert.That(SpinWait.SpinUntil(() => Draw().MeshDrawCalls == 1, TimeSpan.FromSeconds(10)), Is.True);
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

    private PackSet Open(string fields, string? patch = null, string? added = null)
    {
        File.WriteAllText(Path.Combine(_folder, "defs", "material.json"),
            $$$"""
            [
            {"type":"engine:material","id":"paint:brick","add":{{{fields}}}}
            ]
            """);
        if (patch is null)
        {
            return PackSet.Open([_folder]);
        }

        var mod = Path.Combine(_folder, "mod");
        Directory.CreateDirectory(Path.Combine(mod, "defs"));
        File.WriteAllText(Path.Combine(mod, PackManifest.FileName),
            """{"id":"mod","version":"1.0.0","gameVersions":"(,)","dependencies":["paint"]}""");
        File.WriteAllText(Path.Combine(mod, "defs", "change.json"),
            $$$"""
            [
            {"type":"engine:material","id":"paint:brick","patch":{{{patch}}}}
            ]
            """);
        if (added is not null)
        {
            File.WriteAllText(Path.Combine(mod, "defs", "added.json"),
                $$$"""[{"type":"engine:material","id":"mod:painted","add":{{{added}}}}]""");
        }

        return PackSet.Open([_folder, mod]);
    }

    private static ContentLoad Load(PackSet packs, PackMaterials materials) =>
        ContentLoad.Of(packs, ModuleDefTypes.Of(new Module()), new RuleValueCatalogue([]), materials.Load);

    private sealed class Module : IModule
    {
        public NamespacedId Id => new("paint:module");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
        }

        public void RegisterDefTypes(DefTypeRegistry defTypes) =>
            defTypes.Add<MaterialDef>(PackMaterials.DefType, MaterialJson.Default);
    }
}
