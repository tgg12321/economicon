// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// Draws the engine's frames on one GPU device: it makes the targets a frame draws into, and runs one frame
/// at a time between <see cref="BeginFrame"/> and <see cref="EndFrame"/>. A game or a mod draws through this
/// and nothing else (design section 10).
/// </summary>
public interface IRenderer
{
    /// <summary>
    /// The largest width or height a render target may have here: the device's where SDL names one, and
    /// otherwise the largest size all three of SDL's GPU backends guarantee
    /// (work/m4-render-core/progress.md, T2).
    /// </summary>
    public int MaxTargetSize { get; }

    /// <summary>
    /// A target with no window, whose pixels can be read back to memory. The caller disposes it, before the
    /// <c>App</c> the renderer was created from.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A side is 0 or below, or over <see cref="MaxTargetSize"/>.
    /// </exception>
    public OffscreenTarget CreateOffscreenTarget(int width, int height);

    /// <summary>
    /// Starts a frame that draws into <paramref name="target"/>, clearing it to
    /// <paramref name="clearColour"/>. Each clear past the first is work for the GPU and next to none for the
    /// CPU, which is how a timing test makes a frame GPU-bound.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="clears"/> is 0 or below.</exception>
    /// <exception cref="InvalidOperationException">A frame is already running.</exception>
    public void BeginFrame(OffscreenTarget target, Rgba clearColour, int clears);

    /// <summary>Draws the quad over the frame's target, in the middle of it.</summary>
    /// <exception cref="InvalidOperationException">No frame is running.</exception>
    public void DrawQuad(TexturedQuad quad);

    /// <summary>
    /// Hands the frame to the GPU and waits for the GPU to report it finished, so the stamps it gives cover
    /// the GPU's work and not only the CPU's.
    /// </summary>
    /// <exception cref="InvalidOperationException">No frame is running.</exception>
    public FrameStamps EndFrame();
}
