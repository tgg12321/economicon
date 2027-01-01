// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// A mesh instance's transform without the camera: three rows that also turn its normals, then its place. A
/// scale that differs by axis tilts the normals.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ModelToWorld(Vector3 Row0, Vector3 Row1, Vector3 Row2, Vector3 Place)
{
    internal static ModelToWorld Of(Matrix4x4 transform) => new(
        new Vector3(transform.M11, transform.M12, transform.M13),
        new Vector3(transform.M21, transform.M22, transform.M23),
        new Vector3(transform.M31, transform.M32, transform.M33),
        transform.Translation);
}
