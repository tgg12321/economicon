// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Content;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    private const string ProbeDefaults = $$"""
        {"colours":[{{White}}],"numbers":[{"name":"shown","value":0},{"name":"strength","value":1}]}
        """;

    private PackSet OpenProbe(string overrides = "{}")
    {
        CopyProbe("PackProbe.vert");
        CopyProbe("PackProbe.frag");
        return Open(Shader(ProbeDefaults, "PackProbe"), overrides);
    }

    private static (PackMaterials Materials, MeshMaterial Material) Ready(PackStage stage, PackSet packs) =>
        Ready(stage, packs, Surface);

    private static (PackMaterials Materials, MeshMaterial Material) Ready(PackStage stage, PackSet packs, NamespacedId id)
    {
        var materials = new PackMaterials();
        var load = Load(packs, materials, stage.Renderer);
        Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
        materials.Prepare(stage.Renderer);
        stage.Renderer.WaitForEveryTexture();
        var material = default(MeshMaterial);
        stage.RunUntil(() => materials.TryResolve(id, out material));
        return (materials, material);
    }

    private void WriteArt(string name, int width, int height, byte[] pixels)
    {
        var folder = Path.Combine(_folder, "art", "base");
        Directory.CreateDirectory(folder);
        using var png = File.Create(Path.Combine(folder, name + ".png"));
        new PngEncoder().WriteRgba(png, width, height, pixels);
    }

    [Test]
    public void Reload_OfABrokenShader_GoesOnDrawingWithTheOldOne()
    {
        using var packs = Open(Shader($$"""{"colours":[{{Blue}}]}"""));
        using var stage = new PackStage(packs);
        var (materials, before) = Ready(stage, packs);
        foreach (var file in Directory.EnumerateFiles(_folder, "Mesh.frag.*"))
        {
            File.WriteAllBytes(file, File.ReadAllBytes(file)[..100]);
        }

        using var broken = Open(Shader($$"""{"colours":[{{Blue}}]}"""));
        Assert.That(Load(broken, materials, stage.Renderer).Ok, Is.False);

        Assert.That(materials.TryResolve(Surface, out var after), Is.True);
        Assert.That(after, Is.EqualTo(before));
        stage.Begin();
        stage.Draw(after);
        var report = stage.Renderer.EndFrame();
        Assert.That(stage.Pixel(16, 16), Is.EqualTo(Navy));
        Assert.That(report.ToJson(), Does.Contain("\"id\":\"base:ink\"").And.Not.Contain("\"shaderRefusalCount\":0"));
    }

    [Test]
    public void Reload_WhileFramesAreInFlight_LeavesTheirPicturesAlone()
    {
        using var packs = Open(Shader($$"""{"colours":[{{Blue}}]}"""));
        using var stage = new PackStage(packs);
        using var other = stage.Renderer.CreateOffscreenTarget(32, 32);
        var materials = new PackMaterials();
        for (var round = 0; round < 12; round++)
        {
            using var blue = Open(Shader($$"""{"colours":[{{Blue}}]}"""));
            Draw(blue, stage.Target);
            using var white = Open(Shader());
            Draw(white, other);
            Assert.That(stage.Pixel(16, 16), Is.EqualTo(Navy));
            Assert.That(stage.Pixel(16, 16, other), Is.EqualTo(Opaque));
        }

        void Draw(PackSet set, OffscreenTarget onto)
        {
            Assert.That(Load(set, materials, stage.Renderer).Ok, Is.True);
            materials.Prepare(stage.Renderer);
            Assert.That(materials.TryResolve(Surface, out var material), Is.True);
            stage.Begin(onto);
            stage.Draw(material);
            stage.Renderer.EndFrame();
        }
    }

    [Test]
    public void Mesh_TexturedAndSolid_HidesWhatIsDrawnLaterBehindIt()
    {
        CopyStages("MeshTextured");
        WriteArt("mask", 1, 1, [255, 0, 0, 255]);
        var defaults = $$"""{"colours":[{{White}}],"textures":[{"name":"mask","value":"base:mask"}]}""";
        using var packs = Open(Shader(defaults, "MeshTextured"));
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        stage.Begin();
        stage.Draw(material, depth: 0.25f);
        stage.Draw(new MeshMaterial(Green), depth: 0.75f);
        stage.Renderer.EndFrame();
        Assert.That(stage.Pixel(16, 16), Is.EqualTo(Red));
    }

    [TestCase(1f)]
    [TestCase(6f)]
    public void BrightScene_PackMeshAndSky_ShineAsAnEngineMeshOfThatGlow(float strength)
    {
        using var packs = OpenProbe($$"""{"colours":[{"name":"paint","value":[255,90,20,255]}]}""");
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        var ember = new MeshMaterial(new Rgba(255, 90, 20, 255)) { Glow = strength };
        var expected = Picture(() => stage.Draw(ember, size: 0.4f));
        material.Parameters!.SetNumber("strength", strength);
        Assert.That(Picture(() => stage.Draw(material, size: 0.4f)), Is.EqualTo(expected));
        var filled = Picture(() => stage.Draw(ember));
        Assert.That(Picture(() => stage.Renderer.DrawSky(material)), Is.EqualTo(filled));
        material.Parameters.SetNumber("strength", 1);
        Assert.That(Picture(() => stage.Renderer.DrawSky(material with { Glow = strength })), Is.EqualTo(filled));
        Assert.That(Picture(() => stage.Draw(material with { Glow = strength })), Is.EqualTo(filled));

        byte[] Picture(Action draw)
        {
            stage.Begin(clear: BrightStage.Dark);
            stage.Renderer.UseBrightScene(BrightStage.Look);
            draw();
            stage.Renderer.EndFrame();
            return stage.Read();
        }
    }

    [Test]
    public void BrightScene_PackPixelThatIsNotANumber_SpillsNoLight()
    {
        using var packs = OpenProbe("""{"numbers":[{"name":"shown","value":1}]}""");
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        stage.Begin(clear: BrightStage.Dark);
        stage.Renderer.UseBrightScene(BrightStage.Look);
        stage.Draw(material, size: 0.25f);
        stage.Renderer.EndFrame();
        Assert.That(stage.Pixel(16, 16), Is.EqualTo(new Rgba(0, 0, 0, 255)));
        Assert.That(stage.Pixel(6, 16).Red, Is.EqualTo(BrightStage.Dark.Red).Within(1));
    }

    [Test]
    public void Sky_FarFromTheWorldsMiddle_ShowsTheSameDirections()
    {
        using var packs = OpenProbe("""{"numbers":[{"name":"shown","value":2}]}""");
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        var near = Picture(Vector3.Zero);
        var far = Picture(new Vector3(2_000_000, -500_000, 3_000_000));
        Assert.That(far.Zip(near, (one, other) => Math.Abs(one - other)).Max(), Is.LessThanOrEqualTo(1));

        byte[] Picture(Vector3 eye)
        {
            stage.Renderer.BeginFrame(stage.Target, default, 1);
            stage.Renderer.UseCamera(
                RenderPass.Scene, new PerspectiveCamera(eye, eye + new Vector3(1, 0, 2), Vector3.UnitY, 1, 0.1f, 1_000_000));
            stage.Renderer.DrawSky(material);
            stage.Renderer.EndFrame();
            return stage.Read();
        }
    }

    [Test]
    public void Sky_WhosePictureIsStillLoading_IsCountedAsSkipped()
    {
        CopyStages("MeshTextured");
        WriteArt("mask", 1, 1, [255, 0, 0, 255]);
        var defaults = $$"""{"colours":[{{White}}],"textures":[{"name":"mask","value":"base:mask"}]}""";
        using var packs = Open(Shader(defaults, "MeshTextured"));
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        using var late = stage.Renderer.CreateTexture(1, 1, new byte[4]);
        material.Parameters!.SetTexture("mask", late);
        stage.Begin();
        stage.Renderer.DrawSky(material);
        Assert.That(stage.Renderer.EndFrame().MeshInstancesSkipped, Is.EqualTo(1));
        stage.RunUntil(() => late.IsReady);
    }

    [TestCase("MeshTextured", "MeshTextured", "{}", "fragment.spv", "t0", TestName = "Mismatch_TextureNobodyDeclared")]
    [TestCase("PackExtra", "Mesh", "{}", "vertex.spv", "float4", TestName = "Mismatch_ExtraStreamNobodyDeclared")]
    [TestCase("PackGap", "Mesh", "{}", "vertex.spv", "vk::location(9)", TestName = "Mismatch_InputsCountedFromAGap")]
    [TestCase("Mesh", "PackProbe", "{}", "fragment.spv", "TEXCOORD1", TestName = "Mismatch_FragmentReadsWhatTheVertexNeverWrote")]
    [TestCase("Mesh", "PackWide", "{}", "fragment.spv", "256", TestName = "Mismatch_BlockLongerThanTheEngineFills")]
    [TestCase("MeshLit", "Mesh", "{}", "vertex.spv", "t0", TestName = "Mismatch_BufferThePackPathNeverBinds")]
    public void CodeThatNeedsWhatTheDefDoesNotDeclare_IsRefusedByName(
        string vertex, string fragment, string defaults, string field, string named)
    {
        CopyStages("MeshTextured");
        CopyStages("MeshLit");
        CopyProbe("PackExtra.vert");
        CopyProbe("PackGap.vert");
        CopyProbe("PackProbe.frag");
        CopyProbe("PackWide.frag");
        var shader = Shader(defaults).Replace("Mesh.vert", vertex + ".vert", StringComparison.Ordinal)
            .Replace("Mesh.frag", fragment + ".frag", StringComparison.Ordinal);
        using var packs = Open(shader);
        Refused(packs, "base", "defs/surface.json", field);
        using var stage = new PackStage(packs);
        var load = Load(packs, new PackMaterials(), stage.Renderer);
        Assert.That(load.Errors[0].Message, Does.Contain(named));
    }
}
