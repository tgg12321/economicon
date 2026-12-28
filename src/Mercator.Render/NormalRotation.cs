// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// The part of a mesh instance's transform that turns a model normal into a world one: the three rows of its
/// rotation and scale, without its translation and without the camera. A transform scaled the same on every
/// axis leaves the direction exact once the shader makes it length 1 again; one scaled differently on each
/// axis tilts it, as it does in any renderer that sends this rather than the inverse transpose
/// (progress.md, T4).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct NormalRotation(Vector3 Row0, Vector3 Row1, Vector3 Row2)
{
    internal static NormalRotation Of(Matrix4x4 modelToWorld) => new(
        new Vector3(modelToWorld.M11, modelToWorld.M12, modelToWorld.M13),
        new Vector3(modelToWorld.M21, modelToWorld.M22, modelToWorld.M23),
        new Vector3(modelToWorld.M31, modelToWorld.M32, modelToWorld.M33));
}
