// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One over-threshold frame: which submission it was, what it showed and drew, how long its GPU-inclusive
/// interval and its CPU work took, and the zones that CPU work closed.
/// </summary>
/// <param name="SubmittedFrame">The one-based submission this frame was.</param>
/// <param name="ShownTick">The publication tick it drew, or none where the pass runs no session.</param>
/// <param name="ThresholdNanoseconds">What it had to pass to be captured.</param>
/// <param name="FrameTimeNanoseconds">
/// The interval its completion ended, which is the frame's time as the epic defines it: the GPU's work and
/// the wait between completions are both in it.
/// </param>
/// <param name="CpuFrameTimeNanoseconds">
/// The whole CPU frame, which is a part of the interval and never the whole of it
/// (<see cref="FrameEvidence.CpuFrameTime"/>).
/// </param>
/// <param name="CpuTimeToSubmitNanoseconds">The renderer's own part of that CPU frame.</param>
/// <param name="LatestCompletionWhenRead">
/// The newest completion the renderer reported when this one was consumed: how far behind its own frame the
/// observation was. It is reported and never taken off the interval (goal.md).
/// </param>
/// <param name="DrawCalls">How many times the frame told the GPU to draw.</param>
/// <param name="SpritesDrawn">How many sprites it drew, glyphs among them.</param>
/// <param name="MeshInstancesDrawn">How many mesh instances it drew.</param>
/// <param name="OmittedZones">Zones this frame closed that its ring had already dropped.</param>
/// <param name="CpuZones">
/// The zones the frame thread closed while this frame drew, outermost first. They are CPU work alone: what
/// the GPU did with the commands this frame submitted is not in them, and the interval above is the only
/// number here that includes it.
/// </param>
internal sealed record FrameHitchReport(
    long SubmittedFrame,
    long? ShownTick,
    long ThresholdNanoseconds,
    long FrameTimeNanoseconds,
    long CpuFrameTimeNanoseconds,
    long CpuTimeToSubmitNanoseconds,
    long LatestCompletionWhenRead,
    int DrawCalls,
    int SpritesDrawn,
    int MeshInstancesDrawn,
    int OmittedZones,
    IReadOnlyList<FrameZoneReport> CpuZones);
