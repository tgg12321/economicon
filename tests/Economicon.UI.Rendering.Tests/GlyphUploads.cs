// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

internal static class GlyphUploads
{
    private const int LongestWaitForAChunkInSeconds = 30;

    /// <summary>Waits between frames for staged rows, failing if the upload worker stops making progress.</summary>
    public static void WaitForAChunk(Renderer renderer)
    {
        // An unscheduled upload worker can miss any number of frames; wait for its work before drawing.
        if (!renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(LongestWaitForAChunkInSeconds)))
        {
            Assert.Fail(
                $"The upload thread did not stage a glyph page chunk within {LongestWaitForAChunkInSeconds} s.");
        }
    }
}
