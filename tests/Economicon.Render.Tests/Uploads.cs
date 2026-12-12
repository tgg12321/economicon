// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;

namespace Economicon.Render.Tests;

/// <summary>
/// Runs frames until the textures a test drew from have reached the GPU. A texture's pixels are copied on the
/// renderer's upload thread and its copy to the GPU is recorded by a frame, bounded by the per-frame limit, so
/// a texture is ready some frames after it was created (work/m4-render-core/progress.md, T7).
/// </summary>
internal static class Uploads
{
    // A frame that carries nothing is one the upload thread had staged no chunk for yet. A long run of them
    // means the thread is not staging at all, which should be a failed test rather than a test that hangs.
    // An empty frame costs almost nothing, so frames alone are no bound: 64 of them can pass in under a
    // millisecond, which on a PC the owner is gaming on is less than the upload thread may wait to be
    // scheduled. The wait is therefore in time as well, and both have to run out.
    private const int MostFramesCarryingNothingInARow = 64;
    private static readonly TimeSpan LongestWaitForAStagedChunk = TimeSpan.FromSeconds(5);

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
        var sinceAChunkWasStaged = Stopwatch.StartNew();
        while (!Array.TrueForAll(textures, texture => texture.IsReady && !texture.IsCarryingAWrite))
        {
            renderer.BeginFrame(target, Black, clears: 1);
            var report = renderer.EndFrame();
            frames++;
            most = Math.Max(most, report.UploadedBytes);
            total += report.UploadedBytes;
            carryingNothing = report.UploadedBytes == 0 ? carryingNothing + 1 : 0;
            if (report.UploadedBytes > 0)
            {
                sinceAChunkWasStaged.Restart();
            }

            // The textures' own bytes are all these frames can have to carry, so anything past that came from
            // a texture another test left half-uploaded and is being charged to this one.
            if (total > bytesTheyHold)
            {
                Assert.Fail(
                    $"{frames} frames carried {total} bytes, more than the {bytesTheyHold} these {textures.Length} textures hold: a texture left half-uploaded elsewhere was charged to this test.");
            }

            if (carryingNothing > MostFramesCarryingNothingInARow
                && sinceAChunkWasStaged.Elapsed > LongestWaitForAStagedChunk)
            {
                Assert.Fail(
                    $"{carryingNothing} frames over {sinceAChunkWasStaged.Elapsed.TotalSeconds:F1} seconds carried none of the {bytesTheyHold - total} bytes still to reach the GPU of these {textures.Length} textures.");
            }
        }

        return (frames, most, total);
    }
}
