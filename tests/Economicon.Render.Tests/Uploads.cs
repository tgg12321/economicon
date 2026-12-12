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
    // A frame that carries nothing is one the upload thread had staged no chunk for yet. Each of them is
    // submitted to the GPU and waited on, so the thread has had a whole frame to fill one of the renderer's
    // two staging blocks: a run this long means it is not staging at all, which should be a failed test
    // rather than a test that hangs. This bounds frames that do no work, never the upload itself, so a PC
    // busy with another GPU makes each frame longer instead of making the bound too small (T14).
    private const int MostFramesCarryingNothingInARow = 64;

    private static readonly Rgba Black = new(0, 0, 0, 255);

    /// <summary>
    /// Runs empty frames until every texture is ready and carrying no write, and fails the test if they never
    /// are.
    /// </summary>
    public static void Finish(IRenderer renderer, OffscreenTarget target, params Texture[] textures) =>
        Carry(renderer, target, textures);

    /// <summary>
    /// The same, saying how many frames the textures took, the most any one of them carried and what they
    /// carried in all, for a test of how an upload is split over frames.
    /// </summary>
    public static (int Frames, int Most, long Total) Carry(
        IRenderer renderer, OffscreenTarget target, params Texture[] textures)
    {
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
