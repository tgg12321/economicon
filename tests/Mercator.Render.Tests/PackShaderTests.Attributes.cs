// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    [Test]
    public void Mesh_OptionalFloat4IsBudgetedAndReplacedWithTheGeometry()
    {
        var shader = Shader().Insert(1, "\"extra\":\"float4\",");
        using var packs = Open(shader);
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        using var mesh = renderer.CreateMesh(4, 6);
        var material = Prepare(packs, renderer);
        Vector3[] points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        uint[] indices = [0, 1, 2, 0, 2, 3];
        Assert.Throws<ArgumentOutOfRangeException>(() => Update([Vector4.One]).GetAwaiter().GetResult());
        Assert.Throws<ArgumentException>(() => Update([default, default, new Vector4(float.NaN), default]).GetAwaiter().GetResult());
        Update([Vector4.UnitX, Vector4.UnitY, Vector4.UnitZ, Vector4.UnitW]).GetAwaiter().GetResult();
        var bytes = 0;
        Assert.That(SpinWait.SpinUntil(Carry, TimeSpan.FromSeconds(10)), Is.True);
        Assert.That(bytes, Is.EqualTo(4 * (36 + 16) + 6 * 4));
        renderer.BeginFrame(target, default, 1);
        renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 4));
        renderer.DrawMesh(mesh, material, Matrix4x4.Identity, Opaque);
        Assert.That(renderer.EndFrame().MeshDrawCalls, Is.EqualTo(1));
        Assert.That(Pixel(target, 4, 4), Is.EqualTo(Opaque));
        Upload(renderer, target, mesh);
        renderer.BeginFrame(target, default, 1);
        renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 4));
        Assert.Throws<ArgumentException>(() => renderer.DrawMesh(mesh, material, Matrix4x4.Identity, Opaque));
        renderer.EndFrame();

        Task Update(Vector4[] extra) => mesh.UpdateWithAttributesAsync(points, new Vector3[4], new Vector2[4], indices, extra);

        bool Carry()
        {
            renderer.BeginFrame(target, default, 1);
            bytes += renderer.EndFrame().MeshUploadedBytes;
            renderer.WaitForSubmittedFrames();
            return !mesh.IsPending;
        }
    }
}
