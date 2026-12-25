// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// What a measuring presentation scene does to a host before its first measured frame: wait for a state the
/// simulation or the renderer has to reach, and carry the renderer's own rectangle texel to the GPU. Shared
/// by the scenes that open a host (<see cref="HostLoad"/>, <see cref="HeaviestWorldLoad"/>): both must start
/// measuring from a host whose first filled rectangle really appeared, and both wait out their session's
/// setup the same way.
/// </summary>
internal static class HostStart
{
    // Long enough for a session to start and a texel to reach any GPU the engine runs on, short enough that a
    // scene which will never reach its state fails the run rather than hanging it.
    private const int WaitMilliseconds = 10_000;

    /// <summary>Spins until <paramref name="done"/> holds.</summary>
    /// <exception cref="TimeoutException">It did not hold in time, so the setup never finished.</exception>
    internal static void Until(Func<bool> done)
    {
        if (!SpinWait.SpinUntil(done, WaitMilliseconds))
        {
            throw new TimeoutException("Host setup failed to reach the requested session state.");
        }
    }

    /// <summary>
    /// Draws a filled rectangle through a view of its own until one really reaches the picture, then closes
    /// that view. The renderer's texel for filled rectangles reaches the GPU over a frame of its own and a
    /// rectangle drawn before it arrives is skipped, so a scene that measures what it draws starts once one
    /// has been drawn.
    /// </summary>
    internal static void CarryTheRectangleTexelToTheGpu(GameHost host, int width, int height)
    {
        var upload = new NamespacedId("bench:upload");
        host.OpenView(upload, frame =>
        {
            frame.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels(width, height));
            frame.Renderer.DrawRectangle(RenderPass.Overlays, Vector2.Zero, Vector2.One, new Rgba(255, 255, 255, 255));
        });
        Until(() => host.NextFrame(default).SpritesDrawn > 0);
        host.CloseView(upload);
    }
}
