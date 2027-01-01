// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    [Test]
    public void Sky_CoversEachViewBehindEvenTheFirstMesh()
    {
        using var packs = Open(Shader(), mod: "\"replace\":" + Shader($$"""{"colours":[{{Blue}}]}"""));
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        using var target = renderer.CreateOffscreenTarget(24, 12);
        using var other = renderer.CreateOffscreenTarget(7, 15);
        using var mesh = renderer.CreateMesh(4, 6);
        Upload(renderer, target, mesh);
        var sky = Prepare(packs, renderer);
        Draw();
        Assert.That(Pixels.CountOtherThan(Read(other), 0, 0, 255, 255), Is.Zero);
        renderer.BeginFrame(other, default, 1);
        renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 2));
        renderer.DrawSky(sky);
        Assert.Throws<InvalidOperationException>(() => renderer.DrawSky(sky));
        Assert.That(renderer.EndFrame().DrawCalls, Is.EqualTo(1));
        Assert.That(Pixel(target, 0, 0), Is.EqualTo(Navy));
        Assert.That(Pixel(target, 12, 6), Is.EqualTo(Red));
        Assert.That(Pixel(target, 23, 11), Is.EqualTo(Navy));
        Assert.That(Pixels.CountOtherThan(Read(other), 0, 0, 255, 255), Is.Zero);
        Draw();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 16; frame++)
        {
            Draw();
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        renderer.BeginFrame(target, Green, 1);
        Assert.That(renderer.EndFrame().DrawCalls, Is.Zero);
        Assert.That(Pixels.CountOtherThan(Read(target), 0, 255, 0, 255), Is.Zero);

        void Draw()
        {
            renderer.BeginFrame(target, default, 1);
            renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 4));
            renderer.UseTime(1.5f);
            renderer.DrawMesh(mesh, new MeshMaterial(Red), Matrix4x4.CreateTranslation(0, 0, .8f), Opaque, int.MinValue);
            renderer.DrawSky(sky);
            renderer.EndFrame();
            renderer.BeginFrame(other, default, 1);
            renderer.UseCamera(RenderPass.Scene, new PerspectiveCamera(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, 1, 1, 10));
            renderer.DrawSky(sky);
            renderer.EndFrame();
        }
    }

    [Test]
    public void Layout_CarriesLightCameraTimeAndObjectInFixedRows()
    {
        var cameras = new PassCameras();
        var eye = new Vector3(2, 3, 5);
        var camera = new PerspectiveCamera(eye, Vector3.Zero, Vector3.UnitY, 1, 1, 10);
        cameras.Give(RenderPass.Scene, camera, 20, 10);
        var sun = SceneLightConstants.Of(new SceneLight(Vector3.UnitX, Red, Green));
        var model = Matrix4x4.CreateTranslation(7, 8, 9);
        var view = cameras.ShaderView(sun, 4.5f);
        var block = new ShaderConstants(view, model, Navy.Fractions);
        var rows = MemoryMarshal.Cast<ShaderConstants, Vector4>(new[] { block }.AsSpan());
        Assert.That(rows.Length, Is.EqualTo(26));
        Assert.That(rows[0], Is.EqualTo(Red.Fractions));
        Assert.That(rows[1], Is.EqualTo(Green.Fractions));
        Assert.That(rows[2], Is.EqualTo(Vector4.UnitX));
        Assert.That(rows[3], Is.EqualTo(new Vector4(eye, 4.5f)));
        Assert.That(rows[4], Is.EqualTo(new Vector4(20, 10, 0, 0)));
        var matrices = MemoryMarshal.Cast<Vector4, Matrix4x4>(rows[5..]);
        Assert.That(matrices[0], Is.EqualTo(Matrix4x4.CreateLookAtLeftHanded(eye, Vector3.Zero, Vector3.UnitY)));
        Assert.That(matrices[1], Is.EqualTo(Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(1, 2, 1, 10)));
        Assert.That(matrices[2], Is.EqualTo(matrices[0] * matrices[1]));
        Assert.That(Matrix4x4.Invert(matrices[2], out var inverse), Is.True);
        Assert.That(matrices[3], Is.EqualTo(inverse));
        Assert.That(matrices[4], Is.EqualTo(model));
        Assert.That(rows[25], Is.EqualTo(Navy.Fractions));
    }
}
