// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Host;

/// <summary>One frame that went over the budget, with how many of its zones the capture kept.</summary>
/// <param name="Frame">The submission the frame became (<c>FrameReport.SubmittedFrame</c>).</param>
/// <param name="Duration">What the whole host frame cost the thread that owns it.</param>
/// <param name="ZoneCount">Zones of that frame the capture holds, <see cref="CapturedHitches.ZonesAHitch"/> at the most.</param>
/// <param name="ZonesOmitted">Zones the frame closed that the capture could not hold.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Hitch(long Frame, TimeSpan Duration, int ZoneCount, int ZonesOmitted);
