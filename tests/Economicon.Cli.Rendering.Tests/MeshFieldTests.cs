// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// What the mesh field says about the geometry the renderer is carrying for it: a caller that throws the
/// field away draws frames until it says nothing is left, because the renderer refuses to release a mesh it
/// is writing to (<see cref="MeshField.Pending"/>, <c>Mesh.Dispose</c>). The combined scene's measured window
/// replaces this mesh while it draws (<see cref="UploadRun"/>), so a pass cut short in that window is exactly
/// the case this is about.
/// </summary>
[NonParallelizable]
public class MeshFieldTests
{
    private static readonly Rgba Night = new(9, 19, 35, 255);

    // Slow: it makes a GPU device of its own and carries the field's geometry to it twice.
    [Test]
    [Category("Slow")]
    public void Pending_WhileItsMeshIsBeingReplaced_IsTrueUntilTheReplacementHasArrived()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var field = new MeshField(4, 4);
        using var renderer = new Renderer(
            app, new RendererSettings(2, 4, RendererSettings.DefaultUploadBytesPerFrame), log);
        using var target = renderer.CreateOffscreenTarget(field.Width, field.Height);
        field.Prepare(renderer);
        DrawUntilNothingIsPending();

        var replacement = field.Mesh.UpdateAsync(
            field.VertexPositions,
            new Vector3[field.VertexPositions.Length],
            field.TexelCoordinates,
            field.TriangleIndices);

        // No frame has been drawn since, and a replacement reaches the GPU inside a frame, so it cannot have
        // arrived: a field that said otherwise would let a caller release a mesh the renderer is writing to.
        Assert.That(field.Pending, Is.True);
        DrawUntilNothingIsPending();
        Assert.Multiple(() =>
        {
            Assert.That(replacement.IsCompletedSuccessfully, Is.True);
            Assert.That(field.Pending, Is.False);
        });

        void DrawUntilNothingIsPending()
        {
            for (var frame = 0; frame < 256 && field.Pending; frame++)
            {
                renderer.BeginFrame(target, Night, clears: 1);
                renderer.EndFrame();
            }
        }
    }
}
