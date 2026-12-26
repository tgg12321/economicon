// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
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
        Assert.That(field.Pending, Is.False, "the field's first geometry reached the GPU");

        var replacement = field.Mesh.UpdateAsync(
            field.VertexPositions,
            new Vector3[field.VertexPositions.Length],
            field.TexelCoordinates,
            field.TriangleIndices);

        try
        {
            // No frame has been drawn since, and a replacement reaches the GPU inside a frame, so it cannot
            // have arrived: a field that said otherwise would let a caller release a mesh the renderer is
            // still writing to.
            Assert.That(field.Pending, Is.True);
        }
        finally
        {
            // Before the field is released, whatever the assertions made of it: the renderer refuses to
            // release a mesh it is writing to, and a leaked device would take every later fixture with it.
            DrawUntilNothingIsPending();
        }

        Assert.Multiple(() =>
        {
            // The frame that carries the replacement can end before the thread that prepared it has said so.
            Assert.That(
                () => replacement.IsCompletedSuccessfully,
                Is.True.After(30).Seconds.PollEvery(1).MilliSeconds);
            Assert.That(field.Pending, Is.False);
        });

        // Frames until the renderer has it, with a bound on the wait and not on the frames: a loaded machine
        // can take many frames of this empty scene before the thread preparing the geometry has run at all.
        void DrawUntilNothingIsPending()
        {
            var started = Stopwatch.GetTimestamp();
            while (field.Pending && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(30))
            {
                renderer.BeginFrame(target, Night, clears: 1);
                renderer.EndFrame();
            }
        }
    }
}
