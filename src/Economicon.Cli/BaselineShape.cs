// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a pass was measured under beyond the machine, and what this machine's baselines hold the same
/// scenario under instead: the two facts a judgement needs to tell "no baseline yet" from "a baseline of
/// other work" (work/m4-frame-bench/goal.md, *Owner-PC baselines*).
/// </summary>
/// <param name="MeasuredUnder">
/// The shape this pass measured the scenario under - the GPU backend, the frame's size, the frames in flight
/// and the clock its times were taken on - or none for a scenario whose name and machine are the whole
/// identity, which is every scenario measured before shapes existed
/// (<see cref="Economicon.Core.BenchmarkScenario.MeasuredUnder"/>).
/// </param>
/// <param name="StoredUnderOtherShapes">
/// The shapes this machine's baselines hold the scenario under other than this pass's, in the order the file
/// holds them, and none when there are none or when this pass's own shape is among them. A run whose shape
/// is not among them is not comparable with any of them and never written over them
/// (<see cref="BaselineFile.StoredUnderOtherShapes"/>).
/// </param>
public sealed record BaselineShape(string? MeasuredUnder, IReadOnlyList<string> StoredUnderOtherShapes);
