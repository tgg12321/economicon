// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One CPU zone of a captured frame: where in that frame it started, how long it took, and how many of the
/// frame's own zones it ran inside.
/// </summary>
/// <param name="Name">The name the zone was opened under (<see cref="Economicon.Host.FrameZones"/>).</param>
/// <param name="Depth">How many of the frame's zones contain it: 0 for the frame's own outermost zone.</param>
/// <param name="StartNanoseconds">Where in the CPU frame it started.</param>
/// <param name="DurationNanoseconds">How long it took.</param>
internal readonly record struct FrameZoneReport(
    string Name, int Depth, long StartNanoseconds, long DurationNanoseconds);
