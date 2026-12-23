// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Render.Tests;

/// <summary>
/// Runs frames until the textures a test drew from have reached the GPU. A texture's pixels are copied on the
/// renderer's upload thread and its copy to the GPU is recorded by a frame, bounded by the per-frame limit, so
/// a texture is ready some frames after it was created (work/m4-render-core/progress.md, T7).
/// </summary>
internal static class Uploads
{
    // Hold the indices until one frame has carried only the vertices. The two test meshes each
    // fit in two staging blocks. Inspect each report before the next frame overwrites it.
    internal static void FinishMesh(Renderer renderer, Mesh mesh, Func<Task> prepare, Func<FrameReport> draw,
        int vertices, int indices, int skipped)
    {
        var resume = new TaskCompletionSource();
        renderer.AfterMeshChunk = () => resume.Task.Wait(LongestWaitForAChunk);
        try
        {
            prepare().GetAwaiter().GetResult();
            var total = 0;
            for (var frame = 0; frame < 2 && mesh.IsPending; frame++)
            {
                Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWaitForAChunk), Is.True);
                var report = draw();
                renderer.WaitForSubmittedFrames();
                resume.TrySetResult();
                using var json = JsonDocument.Parse(report.ToJson());
                foreach (var item in new[] { json.RootElement, json.RootElement.GetProperty("passes")[1] })
                {
                    Assert.That(item.GetProperty("meshInstancesSkipped").GetInt32(), Is.EqualTo(skipped));
                    Assert.That(item.GetProperty("meshUploadedBytes").GetInt32(), Is.EqualTo(frame == 0 ? vertices : indices));
                    Assert.That(item.GetProperty("meshesPending").GetInt32(), Is.EqualTo(1));
                }

                total += report.MeshUploadedBytes;
            }

            Assert.That(total, Is.EqualTo(vertices + indices));
            Assert.That(mesh.IsReady && !mesh.IsPending, Is.True);
        }
        finally
        {
            resume.TrySetResult();
            renderer.AfterMeshChunk = null;
        }
    }

    // A frame that carries nothing is one the upload thread had staged no chunk for yet. Before each frame
    // the renderer is waited on until a chunk is staged, so on a busy machine a thread the operating system has
    // not run yet costs time, never frames, and a run this long means it is not staging at all, which should
    // be a failed test rather than a test that hangs. This bounds frames that do no work, never the upload
    // itself (T14; Linux CI under the nested gate starved the thread past 64 short frames).
    private const int MostFramesCarryingNothingInARow = 64;

    // How long a frame waits for the upload thread to stage a chunk: a bound on a thread that never runs, so
    // the test fails instead of hanging. It is not a speed limit: a 1024 by 1024 texture's chunks stage in
    // milliseconds even on CI.
    private static readonly TimeSpan LongestWaitForAChunk = TimeSpan.FromSeconds(30);

    private static readonly Rgba Black = new(0, 0, 0, 255);

    /// <summary>Runs empty frames until every texture is ready and carrying no write, and fails if they never are.</summary>
    public static void Finish(IRenderer renderer, OffscreenTarget target, params Texture[] textures) =>
        Carry(renderer, target, textures);

    /// <summary>
    /// The same, saying how many frames the textures took, the most any one of them carried and what they
    /// carried in all, for a test of how an upload is split over frames.
    /// </summary>
    public static (int Frames, int Most, long Total) Carry(
        IRenderer renderer, OffscreenTarget target, params Texture[] textures)
    {
        // Every renderer owns the one texel it fills rectangles from, created with it, so its first frames
        // carry that texel beside the test's own textures and a test measuring uploads waits for it too
        // (work/m5-layout-tree/progress.md, T7).
        if (renderer is Renderer withATexel && Array.IndexOf(textures, withATexel.RectangleTexel) < 0)
        {
            textures = [.. textures, withATexel.RectangleTexel];
        }

        var bytesTheyHold = 0L;
        foreach (var texture in textures)
        {
            bytesTheyHold += (long)texture.Width * texture.Height * OffscreenTarget.BytesPerPixel;
        }

        var frames = 0;
        var most = 0;
        var total = 0L;
        var carryingNothing = 0;
        while (!Array.TrueForAll(textures, texture => texture.IsReady && !texture.IsCarryingAWrite))
        {
            if (renderer is Renderer ours && !ours.WaitUntilATextureChunkIsStaged(LongestWaitForAChunk))
            {
                Assert.Fail(
                    $"The upload thread staged nothing in {LongestWaitForAChunk.TotalSeconds} s while {bytesTheyHold - total} bytes of these {textures.Length} textures waited.");
            }

            renderer.BeginFrame(target, Black, clears: 1);
            var report = renderer.EndFrame();
            frames++;
            most = Math.Max(most, report.UploadedBytes);
            total += report.UploadedBytes;
            carryingNothing = report.UploadedBytes == 0 ? carryingNothing + 1 : 0;

            // The textures' own bytes are all these frames can have to carry, so anything past that came from
            // a texture another test left half-uploaded and is being charged to this one.
            if (total > bytesTheyHold)
            {
                Assert.Fail(
                    $"{frames} frames carried {total} bytes, more than the {bytesTheyHold} these {textures.Length} textures hold: a texture left half-uploaded elsewhere was charged to this test.");
            }

            if (carryingNothing > MostFramesCarryingNothingInARow)
            {
                Assert.Fail(
                    $"{carryingNothing} frames in a row carried none of the {bytesTheyHold - total} bytes still to reach the GPU of these {textures.Length} textures.");
            }
        }

        return (frames, most, total);
    }
}
