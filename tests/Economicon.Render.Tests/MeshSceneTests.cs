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
}
