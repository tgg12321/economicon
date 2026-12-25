// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Cli;

/// <summary>
/// The line a drawn scene says it was measured under, which its baseline is stored under beside the machine:
/// the GPU backend the frames were drawn on, the size of the frame and the frames it left in flight
/// (work/m4-frame-bench/progress.md, T8). One place, so every scene's line reads alike and two of them can be
/// told apart by eye in the committed file. The clock the times were taken on is added by the pass, which
/// chooses it (<see cref="ScenarioMeasurement.TimingMetric"/>).
/// </summary>
internal static class DrawnUnder
{
    /// <summary>The line for one drawn scene's pass.</summary>
    /// <param name="backend">SDL's name for the GPU backend, or none when no device was made.</param>
    /// <param name="width">The width of the frame in pixels.</param>
    /// <param name="height">The height of the frame in pixels.</param>
    /// <param name="framesInFlight">How many frames the scene let the GPU have pending at once.</param>
    public static string Line(string? backend, int width, int height, int framesInFlight) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{backend ?? "no gpu"}, {width}x{height}, {InFlight(framesInFlight)}");

    // Said as a count of frames, singular at one: the line is read by a person looking at the committed file.
    private static string InFlight(int framesInFlight) =>
        framesInFlight == 1 ? "1 frame in flight" : $"{framesInFlight} frames in flight";
}
