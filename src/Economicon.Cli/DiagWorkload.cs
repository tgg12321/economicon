// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// Starts a workload in a run of <c>econ diag</c>: handed the run's profiler, metrics and log, it returns what
/// it does each tick. The built-in load starts this way, and so does a mod's code that takes part. The
/// profiler is capturing, the metrics take a sample every tick and the log has a limit of lines a tick, which
/// a workload's lines count against with every other's. The run
/// drives the tick: before a workload's part of a tick it sets the log's <see cref="JsonLinesLog.Tick"/> and
/// clears its <see cref="JsonLinesLog.System"/>. A workload may set the system to name its own. It may set the
/// tick only to the one it was handed, which changes nothing in a run. The built-in load sets it, because the
/// benchmark and its tests call it with no run around it.
/// </summary>
public delegate Action<long> DiagWorkload(Profiler profiler, MetricSampler metrics, JsonLinesLog log);
