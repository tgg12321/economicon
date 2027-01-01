// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    /// <summary>
    /// Whether a texture, mesh or set of cell records asked for so far has yet to reach the graphics card. It
    /// goes there with the frames drawn, so a picture that needs all of it is drawn again until this is false.
    /// </summary>
    public bool IsAnythingArriving =>
        _loads is { TexturesPending: > 0 } || !_noneIsPreparing.IsSet || _uploads.HoldsAnything;

    /// <summary>
    /// Waits up to <paramref name="longest"/> for what the next frame needs in order to carry more of what is
    /// arriving: loads read, meshes prepared, copies finished.
    /// </summary>
    public void WaitForArrivals(TimeSpan longest)
    {
        var started = Stopwatch.GetTimestamp();
        WaitForSubmittedFrames();
        _loads?.WaitForEveryTexture(longest);
        _noneIsPreparing.Wait(Left());
        _uploads.WaitUntilAChunkIsStaged(Left());

        TimeSpan Left()
        {
            var left = longest - Stopwatch.GetElapsedTime(started);
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }
}
