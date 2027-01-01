// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    private const int CheckedSide = 64;

    private string Textured(string how)
    {
        CopyStages("MeshTextured");
        return Shader($$"""{"colours":[{{White}}],"textures":[{"name":"mask","value":"base:mask"{{how}}}]}""", "MeshTextured");
    }

    private static byte[] BlackAndWhite(int width, int height, Func<int, int, bool> isWhite) =>
        [.. Enumerable.Range(0, width * height).SelectMany(at =>
            isWhite(at % width, at / width) ? new byte[] { 255, 255, 255, 255 } : [0, 0, 0, 255])];

    private static byte RedInTheMiddle(PackStage stage, MeshMaterial material, Mesh mesh, OffscreenTarget target)
    {
        stage.Begin(target);
        stage.Renderer.DrawMesh(mesh, material, Matrix4x4.Identity, Opaque);
        stage.Renderer.EndFrame();
        return stage.Pixel(target.Width / 2, target.Height / 2, target).Red;
    }

    [TestCase("", 0, 255)]
    [TestCase(""","filter":"nearest","edges":"clamp","mipmaps":"off" """, 0, 255)]
    [TestCase(""","filter":"smooth" """, 100, 155)]
    public void Filter_BetweenABlackAndAWhiteTexel_IsSmoothOnlyWhereTheShaderSaysSo(string how, int least, int most)
    {
        WriteArt("mask", 2, 1, BlackAndWhite(2, 1, (x, _) => x == 1));
        using var packs = Open(Textured(how));
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        var red = RedInTheMiddle(stage, material, stage.Square, stage.Target);
        Assert.That(red, least == 0 ? Is.EqualTo(0).Or.EqualTo(most) : Is.InRange(least, most));
    }

    [TestCase("", 255)]
    [TestCase(""","edges":"repeat" """, 0)]
    public void Edges_BeyondThePicture_RepeatOnlyWhereTheShaderSaysSo(string how, int expected)
    {
        WriteArt("mask", 2, 2, BlackAndWhite(2, 2, (x, _) => x == 1));
        using var packs = Open(Textured(how));
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        using var far = stage.Renderer.CreateMesh(4, 6);
        Vector3[] points = [new(-1, -1, 0.5f), new(1, -1, 0.5f), new(1, 1, 0.5f), new(-1, 1, 0.5f)];
        far.UpdateAsync(points, new Vector3[4], Enumerable.Repeat(new Vector2(3.25f, 3.25f), 4).ToArray(), new uint[] { 0, 1, 2, 0, 2, 3 })
            .GetAwaiter().GetResult();
        stage.RunUntil(() => far.IsReady);
        Assert.That(RedInTheMiddle(stage, material, far, stage.Target), Is.EqualTo(expected));
    }

    [TestCase("", false)]
    [TestCase(""","filter":"smooth","mipmaps":"on" """, true)]
    public void Mipmaps_OfAFineCheckSeenFromAfar_AreGreyOnlyWhereTheShaderSaysSo(string how, bool isGrey)
    {
        WriteArt("mask", CheckedSide, CheckedSide, BlackAndWhite(CheckedSide, CheckedSide, (x, y) => (x + y) % 2 == 0));
        using var packs = Open(Textured(how));
        using var stage = new PackStage(packs);
        var (_, material) = Ready(stage, packs);
        using var small = stage.Renderer.CreateOffscreenTarget(CheckedSide / 8, CheckedSide / 8);
        var red = RedInTheMiddle(stage, material, stage.Square, small);
        Assert.That(red is > 120 and < 135, Is.EqualTo(isGrey), $"red {red}");
    }

    [Test]
    public void Sampling_IsInTheFrameReport()
    {
        WriteArt("mask", 1, 1, [255, 0, 0, 255]);
        using var packs = Open(Textured(""","filter":"smooth","edges":"repeat","mipmaps":"on" """));
        using var stage = new PackStage(packs);
        Ready(stage, packs);
        stage.Begin();
        Assert.That(stage.Renderer.EndFrame().ToJson(), Does.Contain("""
            {"name":"mask","value":"base:mask","filter":"smooth","edges":"repeat","mipmaps":"on"}
            """.Trim()));
    }

    [TestCase(""","filter":"soft" """, "{}", "defaults.textures[0].filter")]
    [TestCase(""","edges":"mirror" """, "{}", "defaults.textures[0].edges")]
    [TestCase(""","mipmaps":"yes" """, "{}", "defaults.textures[0].mipmaps")]
    [TestCase("", """{"textures":[{"name":"mask","value":"base:mask","filter":"smooth"}]}""", "values.textures[0].filter")]
    public void Sampling_TheEngineDoesNotKnow_IsRefusedAtItsField(string how, string overrides, string field)
    {
        WriteArt("mask", 1, 1, [255, 0, 0, 255]);
        using var packs = Open(Textured(how), overrides);
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log, new PackArt(packs.Lookup).Open);
        var load = Load(packs, new PackMaterials(), renderer);
        Assert.That(load.Errors.Select(error => error.Ids[^1]), Is.EqualTo(new[] { field }));
    }
}
