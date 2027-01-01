// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// How a scene pass whose light may be brighter than white is shown (<see cref="IRenderer.UseBrightScene"/>).
/// One is white throughout.
/// </summary>
/// <param name="Exposure">What the scene's light is multiplied by before anything else, above 0.</param>
/// <param name="BloomThreshold">How bright the brightest channel must be before its excess glows, after exposure.</param>
/// <param name="BloomStrength">How much of that excess spills over, from 0. At 0 no bloom is drawn or paid for.</param>
/// <param name="BloomWidth">About how far the faintest of it reaches, as a fraction of the view's height, above 0 and at most 1.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct BrightScene(
    float Exposure, float BloomThreshold, float BloomStrength, float BloomWidth)
{
    /// <summary>Starts the bloom at a quarter of the picture's size instead of half, for a weak graphics card.</summary>
    public bool CoarseBloom { get; init; }

    internal (string Field, string Message)? Fault
    {
        get
        {
            if (!(Exposure > 0 && float.IsFinite(Exposure)))
            {
                return ("exposure", "Expected a finite number above zero.");
            }

            if (!(BloomThreshold >= 0 && float.IsFinite(BloomThreshold)))
            {
                return ("bloomThreshold", "Expected a finite number from zero.");
            }

            if (!(BloomStrength >= 0 && float.IsFinite(BloomStrength)))
            {
                return ("bloomStrength", "Expected a finite number from zero.");
            }

            return BloomWidth is > 0 and <= 1
                ? null
                : ("bloomWidth", "Expected a fraction of the view's height above zero and at most one.");
        }
    }
}
