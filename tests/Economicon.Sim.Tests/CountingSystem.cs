// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system that counts its runs on a counter of one world's metric sampler, so a test can tell which world's
/// instruments a system of it recorded on.
/// </summary>
internal sealed class CountingSystem : ISystem
{
    /// <summary>The series its counter appears as on the sampler it was made for.</summary>
    internal const string Runs = "a:runs";

    private readonly Counter<long> _runs;

    internal CountingSystem(MetricSampler metrics) =>
        _runs = metrics.CreateMeter("a:counting").CreateCounter<long>(Runs);

    public void Run(in SystemContext context) => _runs.Add(1);
}
