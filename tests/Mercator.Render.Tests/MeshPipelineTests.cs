// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using static SDL.SDL3;

namespace Mercator.Render.Tests;

[NonParallelizable]
public class MeshPipelineTests
{
    [Test]
    public unsafe void IndexedInstances_KeepTheNearColourWhereTransformedSquaresOverlap()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 1, 65536), log);
        using var target = renderer.CreateOffscreenTarget(64, 32);
        renderer.BeginFrame(target, default, clears: 1);
        using var pipeline = new MeshPipeline(
            app, OffscreenTarget.Format, renderer.SceneDepthFormat, MeshShading.Solid, opaque: true);
        using var vertices = new MeshBuffer<MeshVertex>(app, 4);
        using var indices = new MeshBuffer<uint>(app, 6);
        using var instances = new MeshBuffer<MeshInstance>(app, 2);
        var commands = renderer.FrameCommands;
        vertices.Upload(commands,
        [
            new(new(-0.5f, -0.5f, 0), Vector3.UnitZ, Vector2.Zero, 0),
            new(new(0.5f, -0.5f, 0), Vector3.UnitZ, Vector2.UnitX, 0),
            new(new(0.5f, 0.5f, 0), Vector3.UnitZ, Vector2.One, 0),
            new(new(-0.5f, 0.5f, 0), Vector3.UnitZ, Vector2.UnitY, 0),
        ]);
        indices.Upload(commands, [0, 1, 2, 2, 3, 0]);
        instances.Upload(commands,
        [
            new(Matrix4x4.CreateTranslation(-0.25f, 0, 0.25f), new(1, 0, 1, 1), default),
            new(Matrix4x4.CreateTranslation(0.25f, 0, 0.75f), new(0, 1, 1, 1), default),
        ]);
        var pass = target.BeginScene(commands);
        pipeline.Draw(commands, pass, vertices, indices, instances, 0, 2, new(1, 1, 0, 1), default);
        SDL_EndGPURenderPass(pass);
        renderer.EndFrame();

        var pixels = new byte[64 * 32 * 4];
        target.ReadPixels(pixels);
        Assert.That(pixels.AsSpan((16 * 64 + 12) * 4, 4).ToArray(), Is.EqualTo(new byte[] { 255, 0, 0, 255 }));
        Assert.That(pixels.AsSpan((16 * 64 + 32) * 4, 4).ToArray(), Is.EqualTo(new byte[] { 255, 0, 0, 255 }));
        Assert.That(pixels.AsSpan((16 * 64 + 50) * 4, 4).ToArray(), Is.EqualTo(new byte[] { 0, 255, 0, 255 }));
    }
}
