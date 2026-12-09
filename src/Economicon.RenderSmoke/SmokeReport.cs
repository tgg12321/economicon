// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.RenderSmoke;

/// <summary>
/// What one run found, written as the program's JSON report. A run SDL stopped has an
/// <see cref="Error"/>, SDL's own words, and whatever was known by then.
/// </summary>
public sealed record SmokeReport(
    string SdlVersion,
    string? GpuBackend,
    string? GpuDevice,
    int TargetWidth,
    int TargetHeight,
    IReadOnlyList<PixelCheck> PixelChecks,
    int WarmUpFrames,
    int MeasuredFrames,
    double? AllocatedBytesPerFrame,
    FrameTiming? FrameTiming,
    QuadReport? Quad,
    string? Error)
{
    public string ToJson() => JsonSerializer.Serialize(this, SmokeJsonContext.Default.SmokeReport);
}
