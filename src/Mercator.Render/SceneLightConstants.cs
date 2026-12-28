// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// A scene's light as the lit shader's own constant buffer: each colour as the fraction of full light it
/// stands for and the sun's direction as a vector of length 1, every one padded to four floats, which is how
/// HLSL packs a constant buffer's rows.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct SceneLightConstants(Vector4 SunColour, Vector4 AmbientColour, Vector4 ToTheSun)
{
    internal static SceneLightConstants Of(in SceneLight light) =>
        new(light.SunColour.Fractions, light.AmbientColour.Fractions, new Vector4(light.UnitToTheSun, 0f));
}
