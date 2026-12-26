// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Host;

/// <summary>One profiler zone of a captured hitch, in nanoseconds a reader can add up.</summary>
/// <param name="Name">The name the zone was opened under.</param>
/// <param name="Thread">Which thread closed it: 0 for the thread that owns the host.</param>
/// <param name="StartNanoseconds">Where in the frame it fell, from the first zone the frame opened.</param>
/// <param name="DurationNanoseconds">What the zone took.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct HitchZone(
    string Name, int Thread, long StartNanoseconds, long DurationNanoseconds);
