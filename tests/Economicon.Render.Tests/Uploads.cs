// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Render.Tests;

/// <summary>
/// Runs frames until the textures a test drew from have reached the GPU. A texture's pixels are copied on the
/// renderer's upload thread and its copy to the GPU is recorded by a frame, bounded by the per-frame limit, so
/// a texture is ready some frames after it was created (work/m4-render-core/progress.md, T7).
/// </summary>
internal static class Uploads
{
    // A frame carries at most the renderer's per-frame limit, and the upload thread may not have reached a
    // texture when a frame records: a few frames are expected of a small texture and 32 of the largest. The
    // cap turns an upload that never finishes into a failed test rather than a test that hangs.
    private const int MostFrames = 200;

    private static readonly Rgba Black = new(0, 0, 0, 255);

    /// <summary>Runs empty frames until every texture is ready, and fails the test if they never are.</summary>
    public static void Finish(IRenderer renderer, OffscreenTarget target, params Texture[] textures)
    {
        for (var frame = 0; frame < MostFrames; frame++)
        {
            if (Array.TrueForAll(textures, texture => texture.IsReady))
            {
                return;
            }

            renderer.BeginFrame(target, Black, clears: 1);
            renderer.EndFrame();
        }

        Assert.Fail($"{textures.Length} textures were still not ready after {MostFrames} frames.");
    }
}
