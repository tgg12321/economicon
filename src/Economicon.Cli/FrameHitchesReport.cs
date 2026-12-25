// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a measuring pass's frames over the hitch threshold came to: the threshold itself, how many frames
/// passed it, how many of those the capture holds in full and what it had to leave out. A frame is counted
/// whether or not its zones were kept, so the number here never depends on how much the capture could hold.
/// </summary>
/// <param name="ThresholdNanoseconds">
/// What a completed frame had to pass to be captured: the scenario's maximum budget unless the run named
/// another (<c>--hitch-over</c>). The hitches the scenario is judged on are counted against its own budget
/// and are reported as the scenario's own number.
/// </param>
/// <param name="OverTheThreshold">Completed frames longer than the threshold.</param>
/// <param name="Captured">Those whose zones are here in full.</param>
/// <param name="OmittedCaptures">Those the capture had no room left for.</param>
/// <param name="OmittedZones">Zones of the frames it holds that their frame closed and their ring dropped.</param>
/// <param name="Frames">The frames it holds, in the order they completed.</param>
internal sealed record FrameHitchesReport(
    long ThresholdNanoseconds,
    int OverTheThreshold,
    int Captured,
    int OmittedCaptures,
    int OmittedZones,
    IReadOnlyList<FrameHitchReport> Frames);
