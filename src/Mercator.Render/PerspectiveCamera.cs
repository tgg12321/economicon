// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// Where a pass looks in three dimensions, with nearer things drawn larger: the point the camera stands at,
/// the point it looks at, which way is up from there, how wide a view it takes, and the two distances between
/// which the world is drawn. Each pass of a frame is given one camera
/// (<see cref="IRenderer.UseCamera(RenderPass, in PerspectiveCamera)"/>).
/// </summary>
/// <param name="Position">The world point the camera stands at.</param>
/// <param name="Target">The world point it looks at, which is never where it stands.</param>
/// <param name="Up">
/// Which way is up on the target, as a world direction. It only has to be off the camera's line of sight, not
/// square to it or of any particular length.
/// </param>
/// <param name="FieldOfView">
/// How much of the world the camera takes in from top to bottom, in radians, above 0 and below half a turn.
/// The view across follows from the target's shape, so a square stays square on any target.
/// </param>
/// <param name="Near">The distance in front of the camera where the world starts being drawn, above 0.</param>
/// <param name="Far">The distance beyond which it is not drawn, further off than <paramref name="Near"/>.</param>
/// <remarks>
/// The camera looks along the world's own axes with x to the right, y the way <paramref name="Up"/> says and z
/// away from the camera, and the world between the two distances is drawn at depths 0 to 1, the nearer the
/// smaller: the same depth a flat camera's own z stands for, so meshes drawn through either hide each other
/// the same way (progress.md, T2).
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PerspectiveCamera(
    Vector3 Position, Vector3 Target, Vector3 Up, float FieldOfView, float Near, float Far)
{
    // Two directions whose cross product is shorter than this, once both are of length 1, are parallel enough
    // that the view matrix loses which way is up: the sine of the angle between them is under a thousandth of
    // a radian. .NET's own look-at answers such a pair with a matrix of NaN rather than an exception
    // (progress.md, T2), so the fault is named here instead.
    private const float Parallel = 1e-3f;

    /// <summary>
    /// Throws if nothing can be drawn through this camera, naming the part at fault.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A number is not finite, the field of view is not above 0 and below half a turn, the near distance is
    /// not above 0 and nearer than the far one, the camera stands on the point it looks at, or up runs along
    /// its line of sight.
    /// </exception>
    internal void ThrowIfItCannotBeLookedThrough(string name)
    {
        ThrowIfNotAWorldPoint(Position, "position", name);
        ThrowIfNotAWorldPoint(Target, "target", name);
        ThrowIfNotAWorldPoint(Up, "up", name);

        if (!float.IsFinite(FieldOfView) || FieldOfView <= 0f || FieldOfView >= float.Pi)
        {
            throw new ArgumentOutOfRangeException(
                name,
                FieldOfView,
                "A camera's field of view is how much of the world it takes in from top to bottom, in radians: a finite number above 0 and below half a turn.");
        }

        if (!float.IsFinite(Near) || Near <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                name, Near, "A camera's near distance is how far in front of it the world starts being drawn: a finite number above 0.");
        }

        if (!float.IsFinite(Far) || Far <= Near)
        {
            throw new ArgumentOutOfRangeException(
                name, Far, "A camera's far distance is a finite number further off than its near distance.");
        }

        var sight = Target - Position;
        if (sight.Length() == 0f)
        {
            throw new ArgumentOutOfRangeException(
                name, Target, "A camera's target is the world point it looks at, which is never the point it stands on.");
        }

        // Not >= so that an up of no length, whose normalization is not a number, is refused here too.
        if (!(Vector3.Cross(Vector3.Normalize(sight), Vector3.Normalize(Up)).Length() >= Parallel))
        {
            throw new ArgumentOutOfRangeException(
                name,
                Up,
                "A camera's up is which way is up on the target: it is a direction of some length, and never one along its own line of sight.");
        }
    }

    private static void ThrowIfNotAWorldPoint(Vector3 value, string part, string name)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArgumentOutOfRangeException(
                name, value, $"A camera's {part} is a world point of three finite numbers.");
        }
    }
}
