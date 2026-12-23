// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// How late the engine's own sighting of a GPU completion is: the interval between the last moment the fence
/// watcher saw a frame's fence unsignalled and the moment it stamped that frame as finished. Frame times are
/// measured between those stamps, so this is the part of a frame time the observer could have added rather
/// than the GPU. The watcher starts on a frame only after it has seen the frame before it, so a frame's delay
/// is never longer than its own frame time.
/// </summary>
/// <param name="Frames">Frames retired, each of which contributed a delay.</param>
/// <param name="Delay">The latest retired frame's delay.</param>
/// <param name="Total">Every retired frame's delay added up, so a pass can report its own mean.</param>
/// <param name="Longest">The longest delay any retired frame saw.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct FenceObservation(long Frames, TimeSpan Delay, TimeSpan Total, TimeSpan Longest)
{
    /// <summary>The mean delay over the frames retired, or zero before any frame finished.</summary>
    public TimeSpan Mean => Frames == 0 ? TimeSpan.Zero : Total / Frames;
}
