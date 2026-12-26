// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace SampleScene.Run;

/// <summary>
/// What a run's steady frames allocated: frames drawn once the whole scene was there and nothing was left to
/// load, which is what every frame of a game is. Nothing allocates per frame
/// (.claude/rules/performance.md), so the bytes are 0, and a run reports them so an agent reads that budget
/// off a run with no window open and no profiler (.claude/rules/visibility.md).
/// </summary>
/// <remarks>
/// The count is one thread's own and exact only where nothing collects in the background, which is why both
/// builds of this program set <c>ConcurrentGarbageCollection</c> to false. It covers the thread that draws,
/// so what the loading thread allocates is not on it.
/// </remarks>
/// <param name="Frames">How many steady frames were drawn and counted.</param>
/// <param name="Bytes">The bytes they allocated together, or null where none were drawn.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct SteadyFrames(int Frames, long? Bytes);
