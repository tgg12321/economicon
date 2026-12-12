// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// One snapshot a benchmark scenario took while it ran (<see cref="BenchmarkScenario.Saves"/>): the tick it
/// was taken in, what that tick cost with the copy in it, what the background thread cost to compress and
/// write it, the bytes the snapshot was and the bytes it became, and the managed bytes the background thread
/// allocated for it. The two times are in the units of the clock the host handed the scenario, as a system's
/// are (<see cref="ScenarioSystemTimes"/>): <c>econ bench</c> turns every time in a report into nanoseconds
/// by one rule.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ScenarioSave(
    long Tick,
    long TickTimestamps,
    long BackgroundTimestamps,
    long UncompressedBytes,
    long CompressedBytes,
    long BackgroundAllocatedBytes);
