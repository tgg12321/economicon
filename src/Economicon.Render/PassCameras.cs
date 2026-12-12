// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Economicon.Render;

/// <summary>
/// Where each render pass looks this frame, as the transform from world units to clip space the sprite shader
/// takes. A camera belongs to the frame that gave it, so a frame begins by forgetting every pass's camera and
/// each pass is given one again before anything is drawn into it.
/// </summary>
internal sealed class PassCameras
{
    // Both are made once, so a frame allocates nothing.
    private readonly Vector4[] _worldToClip = new Vector4[SpriteQueue.PassCount];
    private readonly bool[] _given = new bool[SpriteQueue.PassCount];

    internal bool Has(RenderPass pass) => _given[(int)pass];

    internal Vector4 WorldToClip(RenderPass pass) => _worldToClip[(int)pass];

    internal void Forget() => _given.AsSpan().Clear();

    /// <summary>
    /// Gives the pass the camera it draws through for the rest of this frame, over a target of the given size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The camera's zoom or position is not a finite number.</exception>
    /// <exception cref="InvalidOperationException">The pass was already given a camera this frame.</exception>
    internal void Give(RenderPass pass, in OrthographicCamera camera, int width, int height)
    {
        if (camera.Zoom <= 0 || !float.IsFinite(camera.Zoom))
        {
            throw new ArgumentOutOfRangeException(
                nameof(camera),
                camera.Zoom,
                "A camera's zoom is how many pixels one world unit covers, which is a finite number above 0.");
        }

        if (!float.IsFinite(camera.Position.X) || !float.IsFinite(camera.Position.Y))
        {
            throw new ArgumentOutOfRangeException(
                nameof(camera), camera.Position, "A camera's position is a world point of two finite numbers.");
        }

        if (_given[(int)pass])
        {
            throw new InvalidOperationException(
                $"The {pass} pass was already given this frame's camera: a pass draws with one camera a frame.");
        }

        // World units to clip space, where the target spans -1 to 1 with up positive. The camera's position
        // lands at the middle of the target and its zoom scales both axes, under the convention x to the
        // right and y down (work/m4-render-core/progress.md, T1 and T4).
        var across = camera.Zoom * 2f / width;
        var down = -camera.Zoom * 2f / height;
        _worldToClip[(int)pass] = new Vector4(
            across, down, -camera.Position.X * across, -camera.Position.Y * down);
        _given[(int)pass] = true;
    }
}
