// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    [Test]
    public void ManyPackMeshes_SharingTheirValues_TakeOneDrawCallAndMakeNoGarbage()
    {
        const int meshes = 3000;
        using var packs = OpenProbe();
        using var stage = new PackStage(packs, meshes: meshes);
        var (_, material) = Ready(stage, packs);
        Assert.That(Draw(), Is.EqualTo(1));
        material.Parameters!.SetNumber("strength", 1);
        Assert.That(Draw(), Is.EqualTo(1), "a value set to what it was");
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 8; frame++)
        {
            material.Parameters.SetNumber("strength", frame);
            Draw();
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);

        int Draw()
        {
            stage.Begin();
            for (var at = 0; at < meshes; at++)
            {
                stage.Draw(material, size: 0.1f);
            }

            return stage.Renderer.EndFrame().MeshDrawCalls;
        }
    }

    [Test]
    public void PackMeshes_DrawnInOneCall_EachHaveTheirOwnPlaceAndTint()
    {
        using var packs = OpenProbe("""{"numbers":[{"name":"shown","value":4}]}""");
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        stage.Begin();
        var small = Matrix4x4.CreateScale(0.25f);
        stage.Renderer.DrawMesh(stage.Square, material, small * Matrix4x4.CreateTranslation(0.5f, 0.25f, 0.75f), Opaque);
        stage.Renderer.DrawMesh(stage.Square, material, small * Matrix4x4.CreateTranslation(-0.5f, 0.5f, 0.25f), Opaque);
        Assert.That(stage.Renderer.EndFrame().MeshDrawCalls, Is.EqualTo(1));
        Near(stage.Pixel(24, 20), new Vector3(0.5f, 0.25f, 0.75f));
        Near(stage.Pixel(8, 24), new Vector3(0, 0.5f, 0.25f));
        Show(material, what: 0);
        stage.Begin();
        stage.Renderer.DrawMesh(stage.Square, material, small * Matrix4x4.CreateTranslation(0.5f, 0, 0), Red);
        stage.Renderer.DrawMesh(stage.Square, material, small * Matrix4x4.CreateTranslation(-0.5f, 0, 0), Green);
        stage.Renderer.EndFrame();
        Assert.That(stage.Pixel(24, 16), Is.EqualTo(Red));
        Assert.That(stage.Pixel(8, 16), Is.EqualTo(Green));

        static void Near(Rgba shown, Vector3 place)
        {
            var away = (new Vector3(shown.Red, shown.Green, shown.Blue) / 255) - place;
            Assert.That(away.Length(), Is.LessThan(0.05f), $"{shown} for {place}");
        }
    }

    [Test]
    public void PackMeshes_BetweenEngineMeshesAndSprites_KeepTheirValues()
    {
        using var packs = OpenProbe();
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        stage.Begin();
        stage.Renderer.UseLight(RenderPass.Scene, Noon);
        stage.Draw(material, 0.9f);
        stage.Draw(MeshMaterial.Lit(Red, 1), 0.8f);
        stage.Renderer.DrawRectangle(RenderPass.Scene, -Vector2.One, Vector2.One, Red);
        material.Parameters!.SetColour("paint", Green);
        stage.Draw(material, 0.2f);
        stage.Renderer.EndFrame();
        Assert.That(Pixels.CountOtherThan(stage.Read(), 0, 255, 0, 255), Is.Zero);
    }

    [TestCase("opaque", true)]
    [TestCase("translucent", false)]
    public void Blend_SaysWhetherAMeshHidesWhatIsDrawnLaterBehindIt(string blend, bool hides)
    {
        using var packs = Open(Shader($$"""{"colours":[{{Blue}}]}""").Insert(1, $"\"blend\":\"{blend}\","));
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        stage.Begin();
        stage.Draw(material, depth: 0.25f);
        stage.Draw(new MeshMaterial(Green), depth: 0.75f);
        stage.Renderer.EndFrame();
        Assert.That(stage.Pixel(16, 16), Is.EqualTo(hides ? Navy : Green));
    }

    [Test]
    public void ExtraStream_ReplacedOnBuffersUsedBefore_ReachesTheShader()
    {
        CopyProbe("PackExtra.vert");
        var shader = Shader("{}").Replace("Mesh.vert", "PackExtra.vert", StringComparison.Ordinal).Insert(1, "\"extra\":\"float4\",");
        using var packs = Open(shader.Replace("{}", $$"""{"colours":[{{White}}]}""", StringComparison.Ordinal));
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        using var mesh = stage.Renderer.CreateMesh(4, 6);
        Vector3[] points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        foreach (var colour in new[] { Red, Green, Navy, Red, Green, Navy })
        {
            mesh.UpdateWithAttributesAsync(points, new Vector3[4], new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 },
                Enumerable.Repeat(colour.Fractions, 4).ToArray()).GetAwaiter().GetResult();
            stage.RunUntil(() => !mesh.IsPending);
            stage.Begin();
            stage.Renderer.DrawMesh(mesh, material, Matrix4x4.Identity, Opaque);
            stage.Renderer.EndFrame();
            Assert.That(stage.Pixel(16, 16), Is.EqualTo(colour));
        }
    }

    [TestCase("float4", "float4x2")]
    [TestCase("float4x2", "float4x3")]
    public void AShaderReadingMoreExtraRowsThanItsDefSays_IsToldHowMany(string declared, string needed)
    {
        CopyProbe("PackExtraRows.vert");
        var shader = Shader("{}").Replace("Mesh.vert", "PackExtraRows.vert", StringComparison.Ordinal)
            .Insert(1, $"\"extra\":\"{declared}\",");
        using var packs = Open(shader);
        using var stage = new PackStage(packs);

        var load = Load(packs, new PackMaterials(), stage.Renderer);

        Assert.That(load.Errors[0].Message, Does.Contain(needed));
    }

    [Test]
    public void ThreeExtraRows_OfEachVertex_ReachTheShaderEachInItsOwnPlace()
    {
        CopyProbe("PackExtraRows.vert");
        var shader = Shader("{}").Replace("Mesh.vert", "PackExtraRows.vert", StringComparison.Ordinal)
            .Insert(1, "\"extra\":\"float4x3\",");
        using var packs = Open(shader.Replace("{}", $$"""{"colours":[{{White}}]}""", StringComparison.Ordinal));
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        using var mesh = stage.Renderer.CreateMesh(4, 6);
        Vector3[] points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Vector4[] rows = [new(1, 0, 0, 0), new(0, 1, 0, 0), new(0, 0, 1, 1)];
        mesh.UpdateWithAttributesAsync(points, new Vector3[4], new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 },
            Enumerable.Repeat(rows, 4).SelectMany(row => row).ToArray()).GetAwaiter().GetResult();
        stage.RunUntil(() => !mesh.IsPending);
        stage.Begin();
        stage.Renderer.DrawMesh(mesh, material, Matrix4x4.Identity, Opaque);
        stage.Renderer.EndFrame();
        Assert.That(stage.Pixel(16, 16), Is.EqualTo(new Rgba(255, 128, 64, 255)));
    }

    [Test]
    public void SpirV_WithAnyOneWordChanged_IsReadWithoutFailing([Range(1, 4)] int seed)
    {
        var random = new Random(seed);
        var vertex = CompiledShader.Load("MeshLit.vert", "vulkan");
        var fragment = CompiledShader.Load("MeshLit.frag", "vulkan");
        var read = 0;
        for (var change = 0; change < 2000; change++)
        {
            var changedVertex = Changed(vertex);
            var changedFragment = Changed(fragment);
            if (ShaderCode.Matches(changedVertex, "spv", vertex: true) && ShaderCode.Matches(changedFragment, "spv", vertex: false))
            {
                var needs = SpirVNeeds.Of(changedVertex);
                needs.CheckVertex(extraRows: 0, _ => { });
                SpirVNeeds.Of(changedFragment).CheckFragment(0, needs, _ => { });
                read++;
            }
        }

        Assert.That(read, Is.GreaterThan(200));

        byte[] Changed(byte[] code)
        {
            var copy = code.ToArray();
            var words = MemoryMarshal.Cast<byte, uint>(copy.AsSpan());
            words[random.Next(5, words.Length)] = random.Next(4) == 0 ? (uint)random.NextInt64(uint.MaxValue) : (uint)random.Next(64);
            return copy;
        }
    }
}
