// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// Starts a workload in a run of <c>econ diag</c>: handed the run's profiler, metrics and log, it returns what
/// it does each tick. The built-in load starts this way, and so does a mod's code that takes part.
/// </summary>
public delegate Action<long> DiagWorkload(Profiler profiler, MetricSampler metrics, JsonLinesLog log);
