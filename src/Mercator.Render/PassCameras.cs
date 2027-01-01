// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Mercator.Render;

/// <summary>
/// Where each render pass looks this frame, as the transform from world units to clip space the shaders take.
/// A camera belongs to the frame that gave it, so a frame begins by forgetting every pass's camera and each
/// pass is given one again before anything is drawn into it.
/// </summary>
internal sealed class PassCameras
{
    // The plane a sprite or a line lives in under a flat camera: clip space's own middle depth, which is what
    // the scene pass's sprites have always been drawn at (work/m4-render-core/progress.md, T1). A flat camera
    // passes world z straight through to clip z, so a mesh at that depth ties with them.
    private const float FlatSpritePlane = 0.5f;

    // All three are made once, so a frame allocates nothing.
    private readonly Matrix4x4[] _worldToClip = new Matrix4x4[SpriteQueue.PassCount];
    private readonly Matrix4x4[] _flatToClip = new Matrix4x4[SpriteQueue.PassCount];
    private readonly bool[] _given = new bool[SpriteQueue.PassCount];

    private Matrix4x4 _view;
    private Matrix4x4 _projection;
    private Vector3 _eye;

    internal Vector3 Eye => _eye;

    // Clip to world is relative to the eye, so a sky's rays stay exact however far the camera stands out.
    internal ShaderView ShaderView(SceneLightConstants light, in TexelRect where)
    {
        var turned = _view with { M41 = 0, M42 = 0, M43 = 0 };
        if (!Matrix4x4.Invert(turned * _projection, out var fromClip))
        {
            throw new InvalidOperationException("A pack shader requires an invertible camera.");
        }

        return new ShaderView(
            light, new Vector4(_eye, 0), new Vector4(where.Width, where.Height, where.Left, where.Top), _view, _projection,
            WorldToClip(RenderPass.Scene), fromClip);
    }

    internal bool Has(RenderPass pass) => _given[(int)pass];

    /// <summary>World units to clip space, for a mesh, which carries its own position along all three axes.</summary>
    internal Matrix4x4 WorldToClip(RenderPass pass) => _worldToClip[(int)pass];

    /// <summary>
    /// The same, for the pass's sprites and lines, which name a point on two axes only: the camera's own
    /// plane for flat drawings is already folded in, so the shader hands it a world point of (x, y, 0).
    /// </summary>
    internal Matrix4x4 FlatToClip(RenderPass pass) => _flatToClip[(int)pass];

    internal void Forget() => _given.AsSpan().Clear();

    internal void Forget(RenderPass pass) => _given[(int)pass] = false;

    /// <summary>
    /// Gives the pass the flat camera it draws through for the rest of this frame, over a target of the given
    /// size.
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

        ThrowIfThePassAlreadyHasOne(pass);

        // World units to clip space, where the target spans -1 to 1 with up positive. The camera's position
        // lands at the middle of the target and its zoom scales both axes, under the convention x to the
        // right and y down (work/m4-render-core/progress.md, T1 and T4). World z is clip depth as it stands,
        // so a mesh's own z says how deep it is drawn.
        var across = camera.Zoom * 2f / width;
        var down = -camera.Zoom * 2f / height;
        var worldToClip = Matrix4x4.CreateScale(across, down, 1f);
        worldToClip.Translation = new Vector3(-camera.Position.X * across, -camera.Position.Y * down, 0f);
        if (pass == RenderPass.Scene)
        {
            _eye = new Vector3(camera.Position, 0);
            _view = Matrix4x4.CreateTranslation(-_eye);
            _projection = Matrix4x4.CreateScale(across, down, 1);
        }

        Keep(pass, worldToClip, FlatSpritePlane);
    }

    /// <summary>
    /// Gives the pass the perspective camera it draws through for the rest of this frame, over a target of
    /// the given size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The camera is one <see cref="PerspectiveCamera"/> refuses.</exception>
    /// <exception cref="InvalidOperationException">The pass was already given a camera this frame.</exception>
    internal void Give(RenderPass pass, in PerspectiveCamera camera, int width, int height)
    {
        camera.ThrowIfItCannotBeLookedThrough(nameof(camera));
        ThrowIfThePassAlreadyHasOne(pass);

        // SDL's GPU clip space is left-handed, with x right, y up, and z from 0 at the near plane to 1 at the
        // far one; where a backend differs, SDL converts behind the scenes (SDL3 wiki, CategoryGPU,
        // "Coordinate System"). .NET's left-handed view and projection are that convention exactly, measured
        // in progress.md's decision record for T2. A flat drawing under a perspective camera stands in the
        // world's own z = 0 plane.
        var view = Matrix4x4.CreateLookAtLeftHanded(camera.Position, camera.Target, camera.Up);
        var projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(
            camera.FieldOfView, (float)width / height, camera.Near, camera.Far);
        if (pass == RenderPass.Scene)
        {
            _eye = camera.Position;
            _view = view;
            _projection = projection;
        }

        Keep(pass, view * projection, 0f);
    }

    private void Keep(RenderPass pass, Matrix4x4 worldToClip, float flatPlane)
    {
        _worldToClip[(int)pass] = worldToClip;
        _flatToClip[(int)pass] = Matrix4x4.CreateTranslation(0f, 0f, flatPlane) * worldToClip;
        _given[(int)pass] = true;
    }

    private void ThrowIfThePassAlreadyHasOne(RenderPass pass)
    {
        if (_given[(int)pass])
        {
            throw new InvalidOperationException(
                $"The {pass} pass was already given this frame's camera: a pass draws with one camera a frame.");
        }
    }
}
