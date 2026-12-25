// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Host;

/// <summary>One frame that went over the budget, with how many of its zones the capture kept.</summary>
/// <param name="Frame">The submission the frame became (<c>FrameReport.SubmittedFrame</c>).</param>
/// <param name="Duration">
/// The frame's own CPU work: what it cost the thread that owns the host, with the block on a frame in flight
/// taken out, which is what it was judged against the budget on.
/// </param>
/// <param name="WaitedForAFrameInFlight">
/// How long the frame blocked waiting for the oldest frame in flight to complete, which is not in
/// <paramref name="Duration"/>. The views zone still holds it, because the picture is begun inside that zone:
/// a zone longer than the frame's own work is a frame the GPU, the display or the driver held up.
/// </param>
/// <param name="ZoneCount">Zones of that frame the capture holds, <see cref="CapturedHitches.ZonesAHitch"/> at the most.</param>
/// <param name="ZonesOmitted">Zones the frame closed that the capture could not hold.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Hitch(
    long Frame, TimeSpan Duration, TimeSpan WaitedForAFrameInFlight, int ZoneCount, int ZonesOmitted);
