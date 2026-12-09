// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.RenderSmoke;

/// <summary>
/// How long the loop's measured frames took, one entry per frame in the order they ran.
/// <see cref="SubmitMilliseconds"/> is the CPU's part: from a frame's start until its commands were handed to
/// the GPU. <see cref="FrameMilliseconds"/> is the whole frame: from the GPU finishing the frame before until
/// the GPU finishing this one, so it counts work the GPU did after the CPU was done.
/// </summary>
public sealed record FrameTiming(
    string Method,
    int ClearsPerFrame,
    IReadOnlyList<double> SubmitMilliseconds,
    IReadOnlyList<double> FrameMilliseconds);
