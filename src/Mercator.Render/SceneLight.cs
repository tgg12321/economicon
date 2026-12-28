// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// What lights a pass's lit meshes: one sun, which shines from one direction with one colour, and an ambient
/// light that reaches every surface whichever way it faces. A pass is given one of these a frame
/// (a renderers UseLight), the way it is given one camera.
/// </summary>
/// <param name="ToTheSun">
/// The world direction from a surface towards the sun, of any length above nothing: a surface whose normal
/// points this way is lit most.
/// </param>
/// <param name="SunColour">
/// How bright the sun is in each channel, 255 being a channel the sun lights in full. Its alpha is not used:
/// a light has no transparency.
/// </param>
/// <param name="AmbientColour">
/// How much light reaches a surface the sun does not, in each channel. Its alpha is not used either.
/// </param>
/// <remarks>
/// The sun and the ambient together brighten a surface at most to its own colour: a channel where they sum
/// past 255 lights that channel in full and no further, so a lit surface stays within the premultiplied
/// colours the engine blends (progress.md, T4).
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SceneLight(Vector3 ToTheSun, Rgba SunColour, Rgba AmbientColour)
{
    /// <summary><see cref="ToTheSun"/> as a direction of length 1, which is what the shader is given.</summary>
    internal Vector3 UnitToTheSun => Vector3.Normalize(ToTheSun);

    /// <summary>Throws if nothing can be lit by this light, naming the part at fault.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The direction towards the sun is not three finite numbers, or is of no length.
    /// </exception>
    internal void ThrowIfItCannotLightAScene(string name)
    {
        if (!float.IsFinite(ToTheSun.X) || !float.IsFinite(ToTheSun.Y) || !float.IsFinite(ToTheSun.Z)
            || ToTheSun.Length() == 0f)
        {
            throw new ArgumentOutOfRangeException(
                name,
                ToTheSun,
                "A light's direction towards the sun is a world direction of three finite numbers and some length.");
        }
    }
}
